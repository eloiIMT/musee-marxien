# Vue visiteur : implémentation (20/11/2026, revue le 23/12/2026)

Code : `Assets/Museum/Scripts/Visitor/` (+ `Model/MuseumPaths.cs`, shaders `Museum/Overlay` et `Museum/WorldText`).
Installation dans une scène qui a déjà la maquette : **Tools > Virtual Museum > Add Visitor Mode** (déjà fait dans `Sandbox_Maquette.unity` et dans la scène de l'APK, `VirtualMuseum.unity`).
L'ascenseur s'ajoute ensuite avec **Tools > Virtual Museum > Add Elevator**.
Les parcours ne sont pas gérés ici : la vue visiteur ne lit ni ne modifie la session du backend.
**Aucun texte flottant** : tout texte lu par le visiteur fait partie du monde (cartels, plan mural), et il est masqué par les murs et les objets comme n'importe quel objet.

## Déroulé

1. **Atelier → levier de l'ascenseur**, abaissé à la main (le rayon ne l'atteint pas).
2. **Transition** : montée continue dans un tube, **sans fondu ni texte** ; les deux mondes sont échangés pendant que seules les parois sont visibles. Arrivée par une trappe dans la première salle, au pied de son levier, dos au mur.
3. **Dans le musée** :
   - joystick gauche = déplacement continu dans la direction de la **manette gauche**, 1,4 m/s ; joystick droit = rotation par crans de 45° ; **vignette** pendant le déplacement (dans les deux modes) ;
   - **plan mural** de la salle courante : salle bleue = ici, flèche rouge = position + orientation, salles vertes = reliées (gâchette = téléportation avec fondu), grises = non reliées (refusées). Nord en haut, même échelle et même centre dans toutes les salles ;
   - **portes** : une arche sombre par connexion, avec le nom de l'autre salle ; la franchir mène devant la porte correspondante (fondu court) ;
   - **œuvres** : chaque œuvre a son **cartel**, titre + description de l'instance, à sa droite (vu de face). Tableau accroché : petite plaque fixée au mur à côté du cadre, centre à 1,4 m, sans pied ; elle passe à gauche si une porte, le plan mural, un angle ou un autre tableau gêne, et sous le tableau si les deux côtés sont pris. Autres œuvres et tableaux sur chevalet : pupitre posé au sol, plaque inclinée à ~1 m. L'œuvre elle-même est inerte : ni collider, ni réaction au rayon ;
   - **tableaux** : accrochés au mur, centre à 1,55 m (plus haut pour un grand format, pour rester au-dessus du soubassement ; plus bas si le plafond l'impose), ou posés sur un chevalet ailleurs dans la salle, bas du cadre à 0,8 m ;
   - **sculptures** : toutes sur le même socle en bois et marbre, de 0,9 m de haut (0,45 m pour l'octonaute, dont la planète est haute). Le socle fait partie du prefab (`ArtworkSetup.Pedestal`), il suit donc l'œuvre partout.
4. **Levier à côté du plan mural** : l'ascenseur redescend dans l'atelier.

## Architecture

| Classe | Rôle |
|---|---|
| `VisitorMode` | Bascule de mode (affiche l'atelier **ou** le musée échelle 1, jamais les deux : pas de chevauchement quelles que soient les salles créées), fondu entre salles, déplacement du rig, réglages de locomotion |
| `VisitorGuide` | Salle courante, câblage des œuvres de la vue immersive |
| `RoomPlan` | Plan mural unique, replacé sur un mur de la salle courante (mur avec le moins d'œuvres). `MuseumView` miniature sur les mêmes données que la maquette |
| `ElevatorRide`, `ElevatorLever`, `ElevatorShaft` | Trajet en ascenseur entre l'atelier et le musée |
| `MuseumStation` | Place du plan mural, du levier et de la plateforme dans une salle |
| `DoorPortal` | Porte à l'échelle 1, placée par `ConnectionLayout` |
| `ArtworkTarget` | Œuvre (inerte) + son cartel : plaque au mur pour un tableau accroché, pupitre au sol sinon |
| `WallLabels` | Côté où va la plaque de chaque tableau d'un mur (calcul pur, testé en EditMode) |
| `FramedArtwork` | Tableau encadré : le même prefab est plaqué au mur ou incliné de 6° sur son chevalet, selon sa position (`ArtworkPlacement.IsHung`) |
| `RoomCeiling` | Plafond à l'échelle 1 : corniche à denticules, caissons, verrière en lanterneau (caissons partout si la salle est trop petite pour une verrière) |
| `RoomWalls` | Parement des murs : plinthe, soubassement à panneaux interrompu aux portes (`WallPanels`), ombres dans les angles. Saillie de 4 cm au plus, mur plat au-dessus de 0,92 m |
| `Mouldings` | Géométrie pure des moulures, barres et pièces tournées (testée en EditMode), aussi utilisée pour les cadres et pieds des panneaux |
| `CameraOverlay` | Fondu et vignette de confort (aucun texte) |
| `UiKit` | Plaques, cadres moulurés, textes à profondeur (`Museum/WorldText`), boutons |
| `Feedback`, `CuePalette` | Sons et vibrations de toute l'application (voir `interactions.md`, section 5 bis) ; `LocomotionFeedback` : pas et rotation |
| `MuseumPaths` | BFS sur le graphe des salles (testé en EditMode) |

## Justifications (rapport)

> À réécrire, le code a changé depuis : « Passage entre salles par le plan mural » (les portes existent maintenant), « Plan orienté vers l'avant » (il est nord en haut) et « Fondu sans texte à chaque saut » (l'ascenseur n'a pas de fondu).

| Choix | Alternatives | Raison / limite |
|---|---|---|
| Déplacement continu + vignette + rotation par crans | Téléportation libre | Garde la continuité spatiale et l'échelle perçue dans la salle ; vignette et crans de 45° limitent le flux optique périphérique. Limite : sujets sensibles, à vérifier au casque |
| Direction = manette gauche | Direction = tête | Regarder une œuvre en marchant à côté ; cohérent avec la spec 4.1 |
| Passage entre salles par le plan mural | Portes / portails (V2) | Les connexions du modèle n'ont pas de position de porte. Le plan rend visibles le réseau et les chemins alternatifs. Limite : moins « naturel » qu'une porte |
| Plan orienté « vers l'avant » (le haut du plan = la direction où l'on regarde) | Nord en haut comme la maquette | Pas de rotation mentale (principe des plans « vous êtes ici »). Limite : orientation différente de la maquette de l'atelier |
| Un seul plan replacé à chaque changement de salle | Un plan par salle | Même expérience, coût constant quel que soit le nombre de salles |
| Fondu sans texte à chaque saut | Coupure sèche, carte explicative | Pas de glissement visible (confort) ; aucun texte hors du monde. Limite : le changement d'échelle n'est pas expliqué, il doit se comprendre par le plan mural |
| Décor modélisé par le code, ombres de contact stockées dans les sommets (shader `Museum/Architecture`) | Modèles importés, lumières ou ombres temps réel | Suit toute taille de salle sans étirer les moulures ; environ 10 000 triangles et 5 objets affichés par salle, sans lumière ajoutée sur Quest. Limite : les œuvres ne projettent pas d'ombre sur les murs |
| Cartel diégétique : plaque au mur pour un tableau accroché, pupitre au sol sinon | Fiche flottante, panneau collé à la tête | Métaphore du musée réel, toujours lisible sans commande ; l'œuvre reste visible. Limite : texte petit (1,7 cm), il faut s'approcher ; le pupitre d'une œuvre proche d'un mur est poussé à 30 cm de celui-ci |

## À vérifier au casque

- Taille des textes (cartel : titre 3,4 cm sur le pupitre et 2,6 cm au mur, description 1,7 cm ; plan), lisibilité du plan à 1,5 m.
- Pupitres qui gênent le passage ou se chevauchent quand deux œuvres sont proches (aucune collision).
- Le rayon de téléportation XRI (joystick droit vers l'avant) apparaît mais n'a aucune zone cible : à désactiver si gênant.
- Finesse des moulures, des denticules et des barres de la verrière : scintillement éventuel quand la tête bouge.
- Fluidité (72 images/s) avec plusieurs grandes salles.
- Confort de la vignette (angles dans `CameraOverlay`) et vitesse 1,4 m/s.
