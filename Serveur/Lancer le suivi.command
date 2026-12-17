#!/bin/bash
# Double-clic : démarre le serveur de suivi Plongée VR et ouvre la page dans le navigateur.
cd "$(dirname "$0")" || exit 1
if curl -s -o /dev/null --max-time 1 http://localhost:8080/state; then
  echo "Le serveur de suivi tourne déjà : ouverture de la page."
  open "http://localhost:8080"
  exit 0
fi
PY=$(command -v python3 || echo /usr/bin/python3)
(sleep 1.5; open "http://localhost:8080") &
exec "$PY" serveur.py
