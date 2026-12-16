# Simulateur de plongée

Simulateur de plongée sous-marine avec bouteille, en réalité virtuelle, pour **Meta Quest 2**.
Réalisé avec Unity 6 (6000.3.26f1), URP et OpenXR.

![Inflateur à gauche, ordinateur à droite](docs/inflateur-ordinateur.jpg)

> ⚠️ C'est un jeu. Les calculs de paliers ne doivent **jamais** servir à préparer une vraie plongée.

## Ce qu'on peut faire

- Descendre le long d'un mouillage jusqu'à environ 20 m, longer un tombant de 280 m et rejoindre une épave.
- Gérer sa flottabilité : l'air de la stab et la combinaison se compriment avec la profondeur.
- Purger la stab comme en vrai : l'inflateur doit être levé à hauteur d'épaule.
- Surveiller son ordinateur : profondeur, durée, temps sans palier, pression et temps avant réserve.

## Commandes

| Manette | Commande | Action |
|---|---|---|
| Gauche | **Y** | Gonfler la stab (monter) |
| Gauche | **X** | Purger la stab (descendre), inflateur à hauteur d'épaule |
| Droite | **Stick** | Palmer vers où l'on regarde |
| Droite | **A** | Lampe |
| Droite | **B** | Nouvelle plongée, une fois la plongée terminée |
| Les deux | **Poignées** | Serrer et tirer l'eau pour nager |

Pour tourner, on tourne la tête ou le corps.

### Essai sur ordinateur, sans casque

Clavier AZERTY, en mode Play : `Z` `Q` `S` `D` pour palmer, clic droit + souris pour regarder,
`Espace` pour gonfler, `C` pour purger, `Maj` pour lever l'inflateur, `L` pour la lampe, `R` pour recommencer.

## Ouvrir le projet

1. Installer Unity **6000.3.26f1** avec le module **Android** (SDK, NDK et OpenJDK).
2. Ouvrir ce dossier dans Unity Hub. La première ouverture est longue : Unity reconstruit son cache.
3. Ouvrir la scène `Assets/Plongee/Scenes/Plongee.unity`.

Pour l'installer sur le casque : mode développeur activé, casque branché en USB, puis *File > Build And Run* (plateforme Android).

## Organisation

| Dossier | Contenu |
|---|---|
| `Assets/Plongee/Scripts` | Physique, ordinateur, inflateur, bras, poissons |
| `Assets/Plongee/Shaders` | Eau, brume, surface, caustiques |
| `Assets/Plongee/Generated` | Maillages et matériaux générés |
| `AgentScripts/BuildWorld.cs` | Script qui génère tout le décor et la scène |

⚠️ Relancer `BuildWorld.cs` **écrase** les modifications faites à la main dans la scène.
