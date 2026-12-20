# Simudive VR

**Deux plongeurs dans des casques Meta Quest, un directeur de plongée (DP) sur un ordinateur.**

Simudive VR est la version en réalité virtuelle de **[Simudive](https://simudive.com)**, le simulateur pédagogique
d'Alexandre :

- **Fabrice Meuzeret** est parti de Simudive pour créer le **simulateur de plongée en réalité virtuelle**, c'est-à-dire
  ce qu'on voit et vit dans le casque : [meuzer01/simulateur-de-plongee](https://github.com/meuzer01/simulateur-de-plongee) ;
- **Simudive** y est maintenant relié et devient la **console du DP**. Le développement continue ici, avec l'accord de Fabrice.

Réalisé avec Unity 6 (6000.3.26f1), URP et OpenXR. Essayé sur Meta Quest 2.

![Dans le casque : la jauge de stab à gauche, l'ordinateur au poignet droit](docs/casque-jauge-ordinateur.jpg)

> ⚠️ C'est un jeu. Les calculs de paliers ne doivent **jamais** servir à préparer une vraie plongée.

## Le principe : un DP et deux élèves

Les deux élèves plongent avec un casque. Le DP reste en surface, devant son ordinateur : il prépare la plongée,
surveille les deux plongeurs, leur envoie des conseils et crée des imprévus.
Sans la console, le jeu fonctionne normalement en solo.

### La console du directeur de plongée

![La console du directeur de plongée](docs/console-dp.jpg)

- **Avant la mise à l'eau**, le DP règle la plongée : profondeur et durée maximales, mi-pression, réserve, eau douce
  ou salée, puis pour chaque plongeur le bloc, le gaz, le lest, la combinaison et les facteurs de gradient.
  Ces réglages ne changent plus pendant la plongée.
- **Pendant la plongée**, il peut créer des imprévus : courant, visibilité, température de l'eau, fatigue, froid,
  essoufflement et panique, qui augmentent la consommation d'air.
- Il **suit les deux plongeurs** : position, distance entre eux, ordinateur, stab et alarmes.
- Il leur **envoie des messages**, qui s'affichent devant leurs yeux avec un bip et une vibration.
- Il peut **couper l'aide à la stabilisation** (bouton *Aide stab*).
- À la fin, la console affiche un **débriefing** de la plongée.

### Ce qui change dans le casque

- **L'ordinateur du poignet** affiche les mêmes infos et les mêmes alarmes que celui de Simudive. Il est tourné vers
  l'intérieur du poignet, pour se lire sans tordre le bras.
- **Une jauge de stab**, à gauche du champ de vision, montre l'air du gilet, la flottabilité et la vitesse verticale.
- **X gonfle et Y purge.** La purge est douce par petits appuis et rapide quand on maintient le bouton.
- **L'aide à la stabilisation**, active par défaut, aide à rester en place près de l'équilibre.
  Un clic sur le stick gauche la coupe ou la remet.
- **Vitesse de remontée** : l'alarme se déclenche au-dessus de 10 m/min jusqu'à 5 m, puis de 5 m/min jusqu'à la surface
  (15 m/min au-delà de 30 m, 20 m/min au-delà de 50 m).

### Lancer une plongée avec le DP

1. Mettre l'ordinateur et les casques **sur le même Wi-Fi**, avec **Python 3** installé sur l'ordinateur.
2. Démarrer le serveur : double-clic sur `Serveur/Lancer Simudive VR.bat` (Windows)
   ou sur `Serveur/Lancer le suivi.command` (Mac).
3. Ouvrir la console : `http://localhost:8080/simudiveVR.html` (sous Windows, elle s'ouvre toute seule).
   Elle ne commande les casques que depuis l'ordinateur où tourne le serveur.
4. Lancer le jeu dans chaque casque, puis choisir dans la console le casque de chaque plongeur.
5. Régler la plongée et cliquer sur **Mise à l'eau**.

Les détails du Wi-Fi, du serveur et du dépannage sont [plus bas](#jouer-à-deux-et-suivre-la-plongée-sur-un-ordinateur).

## Ce qu'on peut faire sous l'eau

- Descendre le long d'un mouillage jusqu'à environ 20 m, longer un tombant de 280 m et rejoindre une épave.
- Se glisser dans une arche au pied du tombant : un tunnel de 5,5 m, sombre, habité par un banc de petits poissons.
- Descendre dans la cheminée : un trou de 3,6 m dans le plateau (5 m) qui plonge sous la roche et ressort
  sur le tombant vers 17 m. Au-delà de 15 m il y fait noir : la lampe (**A**) révèle alors les couleurs de la roche.
- Gérer sa flottabilité : l'air de la stab et la combinaison se compriment avec la profondeur.
- Purger la stab comme en vrai : l'inflateur doit être levé à hauteur d'épaule.
- Voir l'effet de la stab : une jauge à gauche montre l'air du gilet, la flottabilité et la vitesse verticale.
- Surveiller son ordinateur : profondeur, durée, temps sans palier, pression et temps avant réserve.
- Plonger à deux et se voir sous l'eau, pendant qu'un ordinateur suit les deux plongeurs en direct.

## Commandes

| Manette | Commande | Action |
|---|---|---|
| Gauche | **X** | Gonfler la stab (monter) |
| Gauche | **Y** | Purger la stab (descendre), inflateur à hauteur d'épaule ; bref = doux, maintenu = rapide |
| Gauche | **Clic du stick** | Couper ou remettre l'aide à la stabilisation (le DP peut aussi la couper) |
| Droite | **Stick** | Palmer vers où l'on regarde |
| Droite | **A** | Allumer ou éteindre la lampe, tenue dans la main droite : elle éclaire là où on la pointe |
| Droite | **B** | Nouvelle plongée, une fois la plongée terminée |
| Les deux | **Poignées** | Serrer et tirer l'eau pour nager |

Pour tourner, on tourne la tête ou le corps.

### Essai sur ordinateur, sans casque

Clavier AZERTY, en mode Play : `Z` `Q` `S` `D` pour palmer, clic droit + souris pour regarder,
`Espace` pour gonfler, `C` pour purger, `Maj` pour lever l'inflateur, `G` pour l'aide stab, `L` pour la lampe, `R` pour recommencer.

## Jouer à deux et suivre la plongée sur un ordinateur

Depuis la version 0.5, plusieurs casques peuvent plonger ensemble, et un ordinateur suit la plongée en direct.

- **Dans chaque casque**, on voit les autres plongeurs : un corps simple aux couleurs du plongeur,
  ses palmes qui battent, ses bulles à chaque expiration, et au-dessus de sa tête son nom et sa distance.
  Sa tête suit son regard, et son corps la rattrape avec un peu de retard, comme en vrai.
- **Sur l'ordinateur**, une page web montre les deux ordinateurs de plongée, un de chaque côté,
  les plongeurs dans l'eau, la distance qui les sépare, leurs profils de plongée et leur position vue de dessus.

![Dans le casque : le binôme, son nom et sa distance](docs/binome-dans-le-casque.jpg)

![La page de suivi avec deux plongeurs](docs/suivi-deux-plongeurs.jpg)

### Comment ça marche

```
   🥽 Casque A ──┐                                   ┌──► 💻 console du DP et page de suivi
                 │      📶 le même Wi-Fi             │      (http://localhost:8080)
                 ├────── (par exemple le partage ────┤
                 │      de connexion d'un téléphone) │
   🥽 Casque B ──┘               │                   └──► 📱 ou une tablette sur le même Wi-Fi
                                 ▼
                    💻 PC ou Mac : Serveur/serveur.py
                    reçoit les casques, relaie chacun vers l'autre,
                    sert la page de suivi
```

1. Chaque casque envoie 5 fois par seconde sa position et les infos de son ordinateur de plongée.
2. Le **serveur**, un petit programme Python qui tourne sur l'ordinateur, reçoit ces infos et les affiche sur la page.
3. Il **renvoie aussi à chaque casque la position des autres** : c'est ainsi que les joueurs se voient,
   même quand le Wi-Fi empêche les casques de se parler directement.
4. Il transmet chaque seconde aux casques les **réglages et les messages du DP**.

**Sans serveur, le jeu marche normalement en solo.** Le casque continue d'envoyer ses infos ; si personne
ne les reçoit, elles se perdent sans gêner la plongée. Même sans aucun Wi-Fi, le jeu fonctionne.
À deux sans serveur, les casques se voient seulement si le Wi-Fi les laisse se parler directement :
pour être sûr que les joueurs se voient, **laisser le serveur tourner**.

### 1. Mettre tout le monde sur le même Wi-Fi

C'est **la condition indispensable** : l'ordinateur et tous les casques doivent être connectés **au même réseau Wi-Fi**.
Les paquets des casques ne voyagent que sur ce réseau local ; ils ne passent pas par Internet.

⚠️ Les Wi-Fi d'école, d'université (**eduroam**), d'hôtel ou les Wi-Fi publics **isolent les appareils**
les uns des autres : le serveur ne reçoit rien, même si tout le monde semble connecté.

La solution la plus simple est le **partage de connexion d'un téléphone** :

1. Sur le téléphone, activer le partage de connexion :
   - **iPhone** : *Réglages > Partage de connexion > Autoriser d'autres utilisateurs* (garder cet écran ouvert le temps que les appareils se connectent) ;
   - **Android** : *Paramètres > Réseau > Point d'accès Wi-Fi*.
2. Connecter **l'ordinateur** à ce Wi-Fi.
3. Dans **chaque casque** : *Paramètres rapides > Wi-Fi*, choisir le Wi-Fi du téléphone.
   Si le casque revient tout seul sur un autre Wi-Fi (eduroam par exemple), **oublier** ce réseau dans la liste.

Une box Internet à la maison convient aussi. Le partage de connexion d'un iPhone ne laisse passer entre
appareils que l'IPv6 : le jeu et le serveur s'en occupent tout seuls, il n'y a rien à régler.

### 2. Installer et lancer le serveur

Le serveur n'a besoin que de **Python 3**, sans aucune bibliothèque à installer.

**Sur Windows :**

1. Installer Python 3 depuis [python.org](https://www.python.org/downloads/).
2. **Double-cliquer sur `Serveur/Lancer Simudive VR.bat`** : le serveur démarre et la console du DP s'ouvre.
   - Si Windows affiche un avertissement : *Informations complémentaires*, puis *Exécuter quand même*.
   - Si le pare-feu pose la question, autoriser Python sur les **réseaux privés**. Sinon, les casques ne sont pas vus.
3. Laisser la fenêtre noire ouverte pendant toute la séance : la fermer arrête le serveur.

**Sur Mac :**

1. Vérifier que Python 3 est présent : dans le Terminal, `python3 --version`.
   S'il manque, macOS propose de l'installer ; sinon, le télécharger sur [python.org](https://www.python.org/downloads/).
2. **Double-cliquer sur `Serveur/Lancer le suivi.command`.** Une fenêtre de Terminal s'ouvre, puis la page
   de suivi s'ouvre dans le navigateur sur `http://localhost:8080`. La console du DP est sur
   `http://localhost:8080/simudiveVR.html`.
   - La première fois, macOS peut refuser d'ouvrir le fichier : clic droit dessus, puis **Ouvrir**.
   - Si macOS demande d'autoriser les connexions entrantes pour Python, répondre **Autoriser**.
3. **Laisser la fenêtre du Terminal ouverte** pendant toute la séance : la fermer arrête le serveur.
   Elle affiche aussi l'adresse à ouvrir depuis une tablette ou un téléphone du même Wi-Fi.
4. Pour arrêter : `Ctrl + C` dans le Terminal, ou fermer la fenêtre.

Sur Linux : `python3 Serveur/serveur.py` depuis le dossier du projet.
Le serveur utilise le port **8080** pour la page et le port **47810** (UDP) pour les casques.

### 3. Lancer la plongée à deux

1. Installer la même version du jeu sur les deux casques (voir *Installer sur un casque* plus bas).
2. Vérifier que les deux casques et l'ordinateur sont sur le même Wi-Fi, et que le serveur tourne.
3. **Deux personnes mettent chacune un casque**, puis lancent **Simudive VR** depuis la Bibliothèque
   (rubrique *Sources inconnues*).
   - Les deux casques doivent être **portés en même temps** : un Quest met le jeu en pause dès qu'on l'enlève de la tête.
   - Lancer le jeu depuis le casque, et pas à distance depuis l'ordinateur : sinon il démarre sans le son.
4. Les deux plongeurs démarrent au même endroit ; l'un des deux est automatiquement écarté de 1,5 m
   pour qu'ils ne se retrouvent pas l'un dans l'autre. Chacun voit l'autre devant lui.

### 4. Ce qu'on voit sur la page de suivi

- **À gauche et à droite** : l'ordinateur de plongée de chaque joueur (profondeur, durée, temps sans palier,
  pression, temps avant réserve, alertes), son gilet, sa flottabilité, sa respiration, sa vitesse de remontée,
  sa consommation et la batterie de son casque. Le bouton ✎ donne un nom à chaque casque.
- **Au centre** : la coupe du site avec les plongeurs, leurs bulles, les poissons, le tombant et le bateau.
  Une ligne pointillée relie les deux plongeurs et indique leur distance.
- **Binôme** : la distance entre les plongeurs, **verte** jusqu'à 5 m (*ensemble*), **jaune** jusqu'à 10 m
  (*ils s'éloignent*), **rouge** au-delà (*séparés*), avec l'écart de profondeur.
- **Profils des plongées** : la profondeur et la pression de chacun au fil du temps.
- **Position dans la zone** : la carte vue de dessus, avec le cap de chaque plongeur.

Avec plus de deux casques, cliquer sur un nom en haut de la page l'affiche dans la colonne de droite.
`http://localhost:8080/?demo` montre la page avec un plongeur simulé, sans casque.

### En cas de problème

| Ce qu'on constate | Cause probable et solution |
|---|---|
| La page reste sur « En attente d'un casque » | Le casque n'est pas sur le même Wi-Fi que l'ordinateur, ou ce Wi-Fi isole les appareils (eduroam…). Passer par le partage de connexion d'un téléphone. Sous Windows, vérifier que Python est autorisé dans le pare-feu. |
| Un plongeur est marqué « hors ligne » | Son casque n'envoie plus rien : il a été retiré de la tête (jeu en pause), le jeu est fermé ou le Wi-Fi a changé. |
| Les joueurs ne se voient pas dans les casques | Les deux casques doivent être portés en même temps, et le serveur doit tourner. Vérifier sur la page que les deux sont « en direct ». |
| Pas de son dans le casque | Le jeu a été lancé à distance : le quitter puis le relancer depuis la Bibliothèque. |
| « Serveur injoignable » en haut de la page | Le serveur a été arrêté : relancer `Lancer Simudive VR.bat` (Windows) ou `Lancer le suivi.command` (Mac). |
| La page ne s'ouvre pas : port déjà utilisé | Un serveur tourne déjà : le lanceur ouvre alors simplement la page. |

### Détails techniques

- Chaque casque envoie un paquet JSON en UDP sur le port 47810 : en diffusion IPv4, vers la passerelle du réseau,
  et en IPv6 vers « tous les appareils du réseau » (`ff02::1`).
- Les casques écoutent sur ce même port. Le serveur relaie chaque paquet vers les autres casques, à l'adresse d'où ils écrivent.
- La page reçoit les mises à jour en direct (*Server-Sent Events*). Les noms donnés aux casques sont gardés dans `Serveur/noms.json`.
- Code côté casque : `DiveTelemetry.cs` (envoi et réception), `BuddyManager.cs` et `RemoteDiver.cs` (les autres plongeurs),
  `DiveSettings.cs` (réglages du DP), `DiveComputer.cs` (ordinateur) et `StabGauge.cs` (jauge de stab).
- Code de la console : `Serveur/web/simudiveVR.html` (Simudive) et `Serveur/web/simudive-vr.js` (liaison avec les casques).

## Ouvrir le projet

1. Installer Unity **6000.3.26f1** avec le module **Android** (SDK, NDK et OpenJDK).
2. Ouvrir ce dossier dans Unity Hub. La première ouverture est longue : Unity reconstruit son cache.
3. Ouvrir la scène `Assets/Plongee/Scenes/Plongee.unity`.

### Installer sur un casque

1. Activer le **mode développeur** du casque dans l'appli Meta Horizon du téléphone :
   *Appareils > le casque > Paramètres du casque > Mode développeur*.
2. Brancher le casque en USB, le mettre sur la tête et accepter **« Autoriser le débogage USB »**
   en cochant *Toujours autoriser depuis cet ordinateur*.
3. Dans Unity : *File > Build And Run* (plateforme Android).
   Ou, avec un APK déjà construit : `adb install -r Builds/SimudiveVR.apk`.

## Organisation

| Dossier | Contenu |
|---|---|
| `Assets/Plongee/Scripts` | Physique, ordinateur, inflateur, bras, poissons, réseau et binômes |
| `Assets/Plongee/Shaders` | Eau, brume, surface, caustiques |
| `Assets/Plongee/Generated` | Maillages et matériaux générés |
| `AgentScripts/BuildWorld.cs` | Script qui génère tout le décor et la scène |
| `Serveur` | Serveur (Python), console du DP, page de suivi et lanceurs Windows et Mac |
| `docs` | Images du README |

⚠️ Relancer `BuildWorld.cs` **écrase** les modifications faites à la main dans la scène.
