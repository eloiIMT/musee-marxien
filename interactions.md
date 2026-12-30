# Virtual Museum — Spécification des interactions (état au 16/11/2026)

Statut : **décidé** = validé en séance · **proposé** = recommandation en attente de réponse.

> **Écarts avec le code (relevés le 23/12/2026).** Le code fait foi ; la suite du document garde les décisions d'origine.
>
> | Section | Prévu ici | Dans le code |
> |---|---|---|
> | 2.3, 5 | Grip pour saisir | Gâchette pour cliquer **et** saisir ; le grip ne fait rien (`TriggerRouter`) |
> | 2.2 | Seule la salle survolée ou sélectionnée est en 3D | Les deux à la fois si elles sont différentes (`Maquette`) |
> | 2.5, 5 | Câble tiré d'un côté à l'autre, bouton « Déconnecter » | Mode Liaison : gâchette sur une autre salle pour la relier ou la délier (`Maquette`) |
> | 5 | Point d'attache libre pendant la session | Portes placées automatiquement (`ConnectionLayout`) |
> | 5 | Hauteur : poignée tirée vers soi | Curseur horizontal sur le plan (`HeightSlider`) |
> | 3, 4.2, 6 | Téléporteur provisoire, portes-portails en V2 | Ascenseur animé (`ElevatorRide`) et portes (`DoorPortal`) en place |
> | 3 | Arrivée dans la première salle du parcours | Arrivée dans la première salle du musée (`VisitorMode`) |
> | 5 | Œuvre survolée : contour, titre, panneau | Œuvre inerte, texte sur un cartel, au mur à côté d'un tableau accroché, au sol sinon (`ArtworkTarget`) |
> | 5 | Validation d'étape, montre, guidage, boutons de parcours dans l'ascenseur | Absents du code ; l'écran de l'atelier édite les parcours et choisit celui proposé aux visiteurs (`TourScreen`) |
> | 5 | Onglet Fichier, « Vider le bac » | Absents ; sauvegarde automatique quand une œuvre est posée ou rangée, mais le musée ne se recharge que par le menu Editor **Museum > Load** du backend |

---

## 1. Matériel et entrées

- **Meta Quest 2 + manettes** (pas de hand tracking).
- XR Interaction Toolkit 3.5.1 — sélection via **Near-Far Interactor**.

---

## 2. Mode Organisateur

### 2.1 Espace de travail

Pièce « atelier » sous le musée, contenant :

| Élément | Rôle |
|---|---|
| **Plan mural + maquette** | Tableau **vertical** face à l'utilisateur : plan du musée, édition des salles et œuvres |
| **Écran d'ordinateur** | Interface : catalogue, propriétés, parcours, sauvegarde |
| **Gacha** | Obtenir des œuvres (miniatures en capsule) |
| **Grand bac** | Stockage des objets ; ce qui tombe de loin réapparaît dedans |
| **Gachette** | Créer une salle |
| **Tableau tuto** | Sous le plan, **statique** (liste de toutes les commandes) |
| **Ascenseur + levier** | Passage au mode Visiteur |

### 2.2 Maquette

- **Plan vertical**, accroché comme un tableau (centre ≈ 1,35 m, 1,4 × 1,0 m). Le sol du musée est dans le plan du tableau ; le nord du musée est en haut.
- Plan **2D** (murs bas) par défaut.
- **Seule la salle survolée / sélectionnée passe en 3D** : elle « sort » du tableau vers l'utilisateur (murs pleine hauteur, œuvres visibles) — inspiré Metroid Prime. Réduit les occultations.
- **Taille du plan limitée au tableau** (pas de pan/zoom, échelle auto au chargement). Les zones éloignées sont atteintes **au rayon**.

### 2.3 Sélection et saisie

- Rayon Near-Far pour pointer. Grip = saisir l'objet pointé **au rayon** : il ne vient pas dans la main.
- L'objet suit **le point visé par le rayon sur le plan** (écart de prise conservé, pas de saut) : le curseur reste sur l'élément. Le **fantôme** à cet endroit = position d'atterrissage.
- Relâcher = pose à l'emplacement du fantôme. API appelée **au relâchement seulement** (`SetRoomTransform` / `SetArtworkTransform`).

### 2.4 Salles

- **Création** : Curseur sur le plan → salle fantôme attachée au rayon → gachette = posée (`CreateRoom`). Fantôme rouge si chevauchement.
- **Sélection** : rayon + gâchette sur la salle. Affiche le **gizmo** :
  - **Poignée de coin** → largeur / longueur (`ResizeRoom`)
  - **Curseur de hauteur** → hauteur
  - **Logo central** → déplacer / orienter (aussi : grip directement sur le sol d'une salle)
  - **Éléments sur les côtés** (milieu de chaque mur) → connexions
- **Déplacement** : aimantation grille 0,5 m (échelle réelle) ; rotation = **torsion du poignet** (comme un bouton) autour de l'axe du tableau, crans de 15°.

### 2.5 Connexions

- **Création** : tirer un câble depuis un côté d'une salle vers le côté d'une autre (`ConnectRooms`).
- Représentation maquette : câble entre les salles.

### 2.6 Œuvres

- **Obtention** : gacha **aléatoire**, sans remise (Q24) → capsule → miniature.
- **Placement** : même mécanisme saisie + fantôme. Œuvres manipulables **uniquement dans la salle sélectionnée** (3D).
- Relâcher au-dessus d'une autre salle = **transfert** (`TransferArtwork`).
- **Aimantation au mur** si < 0,5 m (0,75 m pour un tableau), orientée face à la salle.
- **Tableaux (29/12)** : à moins de 0,75 m d'un mur, le tableau y est accroché ; partout ailleurs, il est posé sur un chevalet. Aucune commande supplémentaire (`ArtworkPlacement`).
  - *Pourquoi* : un seul geste règle la position et le support. Le résultat se voit avant de relâcher : l'étiquette dit « au mur » ou « sur chevalet », et un tableau déjà placé change de support pendant le glissement.
  - *Alternative écartée* : un bouton ou un menu pour choisir le support. Ce serait une étape de plus à chaque pose, pour un choix que la position donne déjà.
  - *Limite* : impossible de poser un chevalet à moins de 0,75 m d'un mur (ses pieds et les coins du cadre le traverseraient).
- Plusieurs instances d'une même œuvre possibles.

### 2.7 Écran d'ordinateur

- **Rayon = souris**, gâchette = clic. **Clavier virtuel XR** pour l'édition de texte (titre, description, noms de parcours).

---

## 3. Passage entre modes

- **Organisateur → Visiteur** : levier d'ascenseur ; on s'élève et on arrive **par le dessous** dans le musée.
- **Visiteur → Organisateur** : autre levier, descente vers l'atelier.
- **Version provisoire** : simple téléporteur.
- **Point d'arrivée** : **première salle du parcours sélectionné**.

---

## 4. Mode Visiteur

### 4.1 Locomotion

- **Déplacement continu** (joystick gauche), direction = **manette gauche**.
- **Rotation par crans de 45°** (joystick droit).
- **Vignette** (réduction du champ de vision) pendant le mouvement.

### 4.2 Passage entre salles

- **V1** : **plan mural fixe** dans chaque salle. Pointer une salle + gâchette = téléportation.
  - Seulement vers les **salles connectées** (autres grisées).
  - Arrivée au centre, orienté vers la salle de provenance, fondu court.
- **V2** : portes-portails.

---

## 5. Décisions du 16/11

- **Q24** — Gacha **entièrement aléatoire**, pas de sélection d'œuvre précise (écart assumé vs consigne 4.3, à justifier). Tirage **sans remise** (29/12, `ShuffleBag`) : chaque œuvre sort une fois avant qu'une autre revienne, donc les 21 œuvres du catalogue sortent dans les 21 premiers tirages d'une session.
- **Q26** — Bouton « Vider le bac » sur l'écran. **Tout objet tombé au sol réapparaît dans le bac.**
- **Q29** — Connexions : **autant que l'utilisateur veut**. Contrainte : **distance minimale** entre œuvres et entre salles.
- **Q33** — **Pas de balise lumineuse** pour l'instant.

- **Bac / chute** — Bac = objets hors musée. Œuvre placée arrivant au bac (lâchée dedans ou tombée) = `RemoveArtwork` (perd textes + étapes, message d'avertissement). Salle tombée = retour à sa place, jamais dans le bac.
- **Connexions** — Point d'attache libre le long du mur pendant la session ; au chargement, câble redessiné entre les murs les plus proches. Une connexion par paire de salles.
- **Distances minimales** — Salles : 1 m entre murs. Œuvres : 0,8 m entre centres, davantage pour les tableaux larges (10 cm libres entre deux cadres côte à côte). Fantôme rouge, relâcher = retour position précédente.
- **Gizmo** — Salle saisissable par le logo central **ou directement par son sol** (grip, sans sélection préalable ; la salle est sélectionnée à la saisie) ; désélection = gâchette sur zone vide.
- **Ascenseur** — Boutons = parcours (survol : nom + description) + « Visite libre » ; levier = montée. Levier de descente sous le plan mural de chaque salle.
- **Consulter une œuvre** — Rayon droit ; survol = contour + titre ; gâchette = panneau à côté de l'œuvre (titre, description, badge « Étape n/N » / « Hors parcours »). Fermeture : gâchette ailleurs ou > 4 m.
- **Validation** — < 2 m de l'œuvre de l'étape + panneau ouvert → bouton « Valider l'étape ». Fin = panneau « Parcours terminé » + son. « Étape précédente » sur la montre.
- **Guidage** — Chemin surligné sur le plan mural + montre au poignet (« Étape 2/5 · Salle B » + flèche ; vers le plan mural si cible ailleurs) + contour coloré permanent sur l'œuvre de l'étape.
- **Édition des parcours** — Onglet Parcours sur l'écran (créer / sélectionner / supprimer, nom + description au clavier virtuel). « Mode ajout » : toutes les œuvres pointables, gâchette = ajout en fin. Ordre ↑↓, ✕ = retirer. Maquette : numéros + ligne colorée.

- **Suppression de connexion** — Rayon + gâchette sur le câble = surligné → bouton « Déconnecter » sur l'écran.
- **Redimensionnement** — Coin opposé fixe (recalcul position après `ResizeRoom`), aimantation 0,5 m, minimum 2×2×2 m, cotes affichées pendant le glissement ; œuvres hors murs surlignées en rouge, non déplacées.
- **Sauvegarde / chargement** — Onglet Fichier : Sauvegarder / Charger. Message vert + heure si succès, rouge + erreur si échec. Confirmation avant chargement (modifications non sauvegardées perdues).

- **Saisie au rayon (16/11)** — Remplace la saisie « dans la main » : l'objet suit le point du rayon sur le plan. Hauteur d'une salle : seule poignée pilotée par le mouvement de la main (tirer / repousser).
- **Plan vertical (16/11)** — La maquette est sur un tableau mural vertical, pas sur une table. Hauteur d'une salle = poignée tirée vers soi / repoussée vers le tableau.

## 5 bis. Retours sonores et vibrations (29/12)

Chaque action a **un** retour, à la fois sonore et haptique (`Feedback`, `CuePalette`). Il vient de la main qui agit, ou de l'objet quand c'est lui qui fait le bruit.

| Action | Son | Vibration |
|---|---|---|
| Viser autre chose de cliquable | Tic de bois à peine audible | Effleurement |
| Appuyer sur un bouton / une touche du clavier | Clic de bois / clic plastique | Coup sec léger |
| Sélectionner / désélectionner une salle | Deux notes montantes / descendantes | Double / simple, faible |
| Saisir | Toc feutré | Coup net |
| Glisser : pas de grille / cran de 15° | Tic / double tic | Cran faible / moyen |
| Glisser : aimantation au mur / autre salle | Clac / note douce | Cran marqué / faible |
| Glisser : position refusée / à nouveau valide | Son mat qui descend / note douce | Longue et sourde / légère |
| Hauteur, taille d'une salle | Tics plus aigus en montant / plus graves en agrandissant | Cran faible |
| Changer de mode (joystick) | Une note par mode | Coup net |
| Poser / ranger dans le bac | Choc de bois plein / de plastique | Coup fort puis rebond |
| Créer une salle ou un parcours | Trois notes montantes | Trois coups de plus en plus forts |
| Relier / délier, ajouter / retirer une étape | Montant / descendant | Double coup |
| Demande de confirmation / suppression | Deux notes égales / chute | Deux coups égaux / coup lourd |
| Refus | Deux coups sourds et graves | Deux coups longs |
| Manivelle | Cliquet de plus en plus aigu, puis clac ; mat si bloquée | Un cran par 45°, puis coup fort |
| Capsule | Roule, rebondit, « pop » à l'ouverture | Forte au « pop », puis trois petites |
| Levier | Crans de plus en plus graves, clac lourd, retour du ressort | Crans, puis maximale |
| Ascenseur | Moteur qui suit la vitesse, trappe, carillon d'arrivée | Tremblement continu, double coup à l'arrivée |
| Porte / téléportation par le plan | Souffle / souffle et deux notes | Deux mains / main qui vise |
| Marcher / tourner par crans | Pas sur le parquet / bref souffle | Aucune / légère |

- *Règles* : bois = plan et commandes, métal = machines, plastique = capsules et bac. Ce qui ajoute monte, ce qui retire descend. L'intensité suit l'importance : viser < saisir < résultat.
- *Pourquoi* : au rayon, rien ne résiste sous la main. Les crans rendent sensibles la grille, les angles et l'aimantation, et un refus se perçoit pendant le glissement, sans lire l'étiquette.
- *Alternative écartée* : la vibration générique du rig XRI (0,1 s à chaque survol et à chaque saisie). Identique pour tout, elle se déclenchait aussi pour les objets voisins du rayon ; elle est coupée au démarrage (`TriggerRouter`).
- *Limite* : les sons sont synthétisés (aucun fichier audio) et réglés par calcul ; volumes et amplitudes sont à ajuster au casque, dans `CuePalette`.

## 6. Questions ouvertes

Aucune. V2 prévue : portes-portails, ascenseur animé (remplace téléporteur).

---

## 7. Points de vigilance vis-à-vis des consignes

- **4.3** — gacha purement aléatoire = pas de sélection d'une œuvre précise ; le tirage sans remise garantit seulement de toutes les obtenir en 21 tirages au plus (voir Q24).
- **4.1** — plan limité au tableau : justifier l'accès aux bords par le rayon (précision réduite sur les petites cibles lointaines).
- **6.3** — le modèle ne stocke ni côté de connexion, ni salle d'entrée, ni état « rangé » : tout ce qui en dépend doit être recalculé ou rester hors modèle.
