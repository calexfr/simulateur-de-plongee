#!/usr/bin/env python3
"""Serveur de suivi Plongée VR.

Reçoit les infos envoyées en Wi-Fi par les casques (UDP, port 47810)
et les affiche en direct dans une page web (http://localhost:8080).
Python 3 seul suffit : aucune bibliothèque à installer.

    python3 serveur.py            # ports par défaut
    python3 serveur.py --web 8000 # autre port pour la page
"""

import argparse
import ipaddress
import json
import os
import queue
import socket
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse

ICI = os.path.dirname(os.path.abspath(__file__))
WEB = os.path.join(ICI, "web")
FICHIER_NOMS = os.path.join(ICI, "noms.json")
PERDU_APRES = 4.0        # secondes sans nouvelles : le casque est signalé « hors ligne »
OUBLIE_APRES = 30 * 60   # secondes sans nouvelles : le casque disparaît de la page

TYPES = {
    ".html": "text/html; charset=utf-8",
    ".js": "text/javascript; charset=utf-8",
    ".css": "text/css; charset=utf-8",
    ".svg": "image/svg+xml",
    ".png": "image/png",
    ".ico": "image/x-icon",
}


class Etat:
    """Dernières infos de chaque casque, partagées entre le récepteur UDP et les pages web."""

    def __init__(self):
        self.verrou = threading.Lock()
        self.plongeurs = {}   # id -> dict
        self.abonnes = set()  # files des pages connectées
        self.adresses = {}    # id -> {adresse du casque: (socket, dernière réception)}
        self.consignes = {}   # id -> dernières consignes du directeur de plongée pour ce casque
        self.noms = self._lire_noms()

    def donner_consignes(self, casques):
        """Consignes de la console Simudive (simudiveVR.html), par casque. Elles remplacent les précédentes."""
        consignes = {str(i)[:16]: dict(c) for i, c in casques.items() if isinstance(c, dict)}
        with self.verrou:
            self.consignes = consignes
        self.envoyer_consignes()

    def envoyer_consignes(self):
        """L'UDP peut perdre un paquet : les consignes complètes repartent chaque seconde, le casque ignore les répétitions."""
        maintenant = time.time()
        envois = []
        with self.verrou:
            for ident, consigne in self.consignes.items():
                adresses = [(s, a) for a, (s, vu) in self.adresses.get(ident, {}).items() if maintenant - vu < 10]
                if adresses:
                    paquet = json.dumps(dict(consigne, type="dp", to=ident), ensure_ascii=False, separators=(",", ":")).encode()
                    envois += [(s, a, paquet) for s, a in adresses]
        for s, a, paquet in envois:
            try:
                s.sendto(paquet, a)
            except OSError:
                pass

    def repeter_consignes(self):
        while True:
            time.sleep(1.0)
            self.envoyer_consignes()

    def _lire_noms(self):
        try:
            with open(FICHIER_NOMS, encoding="utf-8") as f:
                return json.load(f)
        except (OSError, ValueError):
            return {}

    def renommer(self, ident, nom):
        nom = nom.strip()[:24]
        with self.verrou:
            if nom:
                self.noms[ident] = nom
            else:
                self.noms.pop(ident, None)
            with open(FICHIER_NOMS, "w", encoding="utf-8") as f:
                json.dump(self.noms, f, ensure_ascii=False, indent=1)
            p = self.plongeurs.get(ident)
            if p:
                p["name"] = self.noms.get(ident, "")
        self.diffuser({"type": "rename", "id": ident, "name": nom})

    def recevoir(self, paquet, adresse, sock=None):
        ident = str(paquet.get("id", ""))[:16]
        if not ident:
            return
        maintenant = time.time()
        with self.verrou:
            p = self.plongeurs.get(ident)
            seq = int(paquet.get("seq", 0))
            if p:
                # Le même paquet arrive par plusieurs chemins (diffusion + passerelle) : on garde le plus récent.
                # Après 2 s de silence, un petit numéro vient d'une appli relancée, pas d'un doublon.
                if seq <= p["seq"] and p["seq"] - seq < 100 and maintenant - p["seen"] < 2.0:
                    return
                if seq < p["seq"]:  # l'appli a redémarré
                    p["history"] = []
            else:
                p = {"history": [], "profile": None}
                self.plongeurs[ident] = p
            profil = paquet.pop("profile", None)
            if profil:
                p["profile"] = profil
            historique = p["history"]
            t = float(paquet.get("time", 0))
            if historique and t + 1 < historique[-1][0]:
                historique.clear()  # nouvelle plongée
            if not historique or t - historique[-1][0] >= 1.0:
                historique.append([round(t, 1), round(float(paquet.get("depth", 0)), 2), round(float(paquet.get("tank", 0)), 1)])
                del historique[:-7200]
            p.update(paquet)
            p["seq"] = seq
            p["ip"] = adresse[0].split("%")[0]
            p["seen"] = maintenant
            p["name"] = self.noms.get(ident, "")
            message = dict(paquet, ip=p["ip"], name=p["name"])
            if profil:
                message["profile"] = profil
            # Relais : chaque casque reçoit les autres, même si le Wi-Fi les empêche de se parler directement.
            if sock is not None:
                self.adresses.setdefault(ident, {})[adresse] = (sock, maintenant)
            cibles = [
                (s, a)
                for autre, adresses in self.adresses.items() if autre != ident
                for a, (s, vu) in adresses.items() if maintenant - vu < 10
            ]
            relais = json.dumps(dict(paquet, name=p["name"]), ensure_ascii=False, separators=(",", ":")).encode() if cibles else b""
        for s, a in cibles:
            try:
                s.sendto(relais, a)
            except OSError:
                pass
        self.diffuser({"type": "diver", "diver": message})

    def instantane(self):
        maintenant = time.time()
        with self.verrou:
            for ident in [i for i, p in self.plongeurs.items() if maintenant - p["seen"] > OUBLIE_APRES]:
                del self.plongeurs[ident]
            return {
                "type": "snapshot",
                "divers": [dict(p, age=round(maintenant - p["seen"], 1)) for p in self.plongeurs.values()],
            }

    def presence(self):
        maintenant = time.time()
        with self.verrou:
            return {"type": "presence", "divers": [{"id": i, "age": round(maintenant - p["seen"], 1)} for i, p in self.plongeurs.items()]}

    def diffuser(self, message):
        texte = json.dumps(message, ensure_ascii=False, separators=(",", ":"))
        with self.verrou:
            abonnes = list(self.abonnes)
        for file in abonnes:
            try:
                file.put_nowait(texte)
            except queue.Full:
                pass  # page trop lente : elle rattrapera avec le prochain message

    def abonner(self):
        file = queue.Queue(maxsize=200)
        with self.verrou:
            self.abonnes.add(file)
        return file

    def desabonner(self, file):
        with self.verrou:
            self.abonnes.discard(file)


def ouvrir_udp(port, ipv6):
    s = socket.socket(socket.AF_INET6 if ipv6 else socket.AF_INET, socket.SOCK_DGRAM)
    s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    if hasattr(socket, "SO_REUSEPORT"):
        s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEPORT, 1)
    if not ipv6:
        s.bind(("0.0.0.0", port))
        return s
    s.setsockopt(socket.IPPROTO_IPV6, socket.IPV6_V6ONLY, 1)
    s.bind(("::", port))
    # Certains partages de connexion (iPhone) ne laissent passer que l'IPv6 entre appareils :
    # le casque envoie alors à « tous les appareils du réseau » (ff02::1).
    groupe = socket.inet_pton(socket.AF_INET6, "ff02::1")
    for index, _nom in socket.if_nameindex():
        try:
            s.setsockopt(socket.IPPROTO_IPV6, socket.IPV6_JOIN_GROUP, groupe + index.to_bytes(4, "little"))
        except OSError:
            pass
    return s


def ecouter_udp(etat, port, ipv6=False):
    try:
        s = ouvrir_udp(port, ipv6)
    except OSError as e:
        print(f"  (réception {'IPv6' if ipv6 else 'IPv4'} indisponible : {e})", flush=True)
        return
    connus = set()
    while True:
        try:
            donnees, adresse = s.recvfrom(65535)
        except ConnectionResetError:
            continue  # Windows : un casque vient de se fermer, la réception des autres continue
        try:
            paquet = json.loads(donnees.decode("utf-8"))
        except (UnicodeDecodeError, ValueError):
            continue
        if not isinstance(paquet, dict) or paquet.get("type") != "diver":
            continue
        ident = paquet.get("id")
        if ident not in connus:
            connus.add(ident)
            print(f"  ➜ Casque {ident} connecté depuis {adresse[0]}", flush=True)
        etat.recevoir(paquet, adresse, s)


def creer_gestionnaire(etat):
    class Gestionnaire(BaseHTTPRequestHandler):
        server_version = "PlongeeVR/1.0"

        def log_message(self, *args):
            pass  # journal silencieux

        def handle(self):
            try:
                super().handle()
            except (ConnectionResetError, BrokenPipeError):
                pass  # page fermée ou rechargée : rien à signaler

        def do_GET(self):
            chemin = urlparse(self.path).path
            if chemin == "/events":
                return self.flux()
            if chemin == "/state":
                return self.envoyer(200, json.dumps(etat.instantane(), ensure_ascii=False).encode(), "application/json")
            if chemin == "/":
                chemin = "/index.html"
            fichier = os.path.normpath(os.path.join(WEB, chemin.lstrip("/")))
            if not fichier.startswith(WEB + os.sep) or not os.path.isfile(fichier):
                return self.envoyer(404, b"Introuvable", "text/plain; charset=utf-8")
            with open(fichier, "rb") as f:
                contenu = f.read()
            self.envoyer(200, contenu, TYPES.get(os.path.splitext(fichier)[1], "application/octet-stream"))

        def consignes_dp(self):
            # Seul l'ordinateur du directeur de plongée commande les casques, et seulement depuis la console.
            if not ipaddress.ip_address(self.client_address[0]).is_loopback:
                return self.envoyer(403, "Réservé à l'ordinateur du DP".encode(), "text/plain; charset=utf-8")
            if self.headers.get_content_type() != "application/json":
                return self.envoyer(415, b"JSON attendu", "text/plain; charset=utf-8")
            try:
                longueur = int(self.headers.get("Content-Length", 0))
                if not 0 < longueur <= 65536:
                    raise ValueError
                demande = json.loads(self.rfile.read(longueur).decode("utf-8"))
                etat.donner_consignes(demande["casques"])
            except (ValueError, KeyError, TypeError, AttributeError):
                return self.envoyer(400, b"Demande invalide", "text/plain; charset=utf-8")
            self.envoyer(204, b"", "text/plain")

        def do_POST(self):
            if urlparse(self.path).path == "/dp":
                return self.consignes_dp()
            if urlparse(self.path).path != "/rename":
                return self.envoyer(404, b"Introuvable", "text/plain; charset=utf-8")
            try:
                longueur = min(int(self.headers.get("Content-Length", 0)), 4096)
                demande = json.loads(self.rfile.read(longueur).decode("utf-8"))
                etat.renommer(str(demande["id"])[:16], str(demande.get("name", "")))
            except (ValueError, KeyError):
                return self.envoyer(400, b"Demande invalide", "text/plain; charset=utf-8")
            self.envoyer(204, b"", "text/plain")

        def envoyer(self, code, contenu, type_mime):
            self.send_response(code)
            self.send_header("Content-Type", type_mime)
            self.send_header("Content-Length", str(len(contenu)))
            self.send_header("Cache-Control", "no-store")
            self.end_headers()
            self.wfile.write(contenu)

        def flux(self):
            """Server-Sent Events : la page reçoit chaque paquet dès son arrivée."""
            self.send_response(200)
            self.send_header("Content-Type", "text/event-stream; charset=utf-8")
            self.send_header("Cache-Control", "no-store")
            self.send_header("Connection", "keep-alive")
            self.end_headers()
            file = etat.abonner()
            try:
                self.wfile.write(f"data: {json.dumps(etat.instantane(), ensure_ascii=False)}\n\n".encode())
                self.wfile.flush()
                dernier_etat = time.time()
                while True:
                    try:
                        texte = file.get(timeout=1.0)
                        self.wfile.write(f"data: {texte}\n\n".encode())
                    except queue.Empty:
                        self.wfile.write(b": ok\n\n")  # maintient la connexion
                    if time.time() - dernier_etat > 2.0:
                        # Rappel régulier : la page voit qui est hors ligne.
                        dernier_etat = time.time()
                        self.wfile.write(f"data: {json.dumps(etat.presence())}\n\n".encode())
                    self.wfile.flush()
            except (BrokenPipeError, ConnectionResetError, OSError):
                pass
            finally:
                etat.desabonner(file)

    return Gestionnaire


def adresses_locales():
    adresses = set()
    try:
        for info in socket.getaddrinfo(socket.gethostname(), None, socket.AF_INET):
            adresses.add(info[4][0])
    except OSError:
        pass
    try:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
            s.connect(("8.8.8.8", 53))
            adresses.add(s.getsockname()[0])
    except OSError:
        pass
    # Partage de connexion du Mac : interface bridge100, en général 192.168.2.1
    try:
        import subprocess
        sortie = subprocess.run(["ifconfig"], capture_output=True, text=True, timeout=3).stdout
        for ligne in sortie.splitlines():
            ligne = ligne.strip()
            if ligne.startswith("inet ") and not ligne.startswith("inet 127."):
                adresses.add(ligne.split()[1])
    except (OSError, subprocess.SubprocessError):
        pass
    return sorted(a for a in adresses if not a.startswith("127.") and not a.startswith("169.254."))


def main():
    parser = argparse.ArgumentParser(description="Suivi en direct des plongeurs Plongée VR")
    parser.add_argument("--web", type=int, default=8080, help="port de la page web (8080)")
    parser.add_argument("--udp", type=int, default=47810, help="port de réception des casques (47810)")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")  # accents et flèches dans la console Windows

    etat = Etat()
    threading.Thread(target=etat.repeter_consignes, daemon=True).start()
    threading.Thread(target=ecouter_udp, args=(etat, args.udp), daemon=True).start()
    threading.Thread(target=ecouter_udp, args=(etat, args.udp, True), daemon=True).start()
    serveur = ThreadingHTTPServer(("0.0.0.0", args.web), creer_gestionnaire(etat))
    serveur.daemon_threads = True

    print("\n  Plongée VR — suivi des plongeurs en direct\n")
    print(f"  Console du DP :       http://localhost:{args.web}/simudiveVR.html")
    print(f"  Page de suivi :       http://localhost:{args.web}")
    for a in adresses_locales():
        print(f"  Sur le même Wi-Fi :   http://{a}:{args.web}")
    print(f"\n  En attente des casques (UDP {args.udp})…  Ctrl+C pour arrêter.\n", flush=True)
    try:
        serveur.serve_forever()
    except KeyboardInterrupt:
        print("\n  Serveur arrêté.")


if __name__ == "__main__":
    main()
