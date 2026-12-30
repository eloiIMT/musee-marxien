# Musée marxien

Projet étudiant en VR (Unity, Meta Quest 2 avec manettes) : on aménage un musée sur un plan mural miniature (mode Organisateur), puis on le visite à l'échelle 1 (mode Visiteur). La note porte surtout sur la qualité et la justification des interactions 3D ; l'énoncé est dans `consignes.md`.

## Où est quoi

- `Assets/Museum/` : notre code (`VirtualMuseum.App`), ses tests et ses menus Editor. Chaque classe a un `<summary>` à jour qui décrit son comportement : le lire avant de la modifier.
- `Assets/VirtualMuseum/` : backend fourni par l'enseignant. L'énoncé demande de construire autour sans le modifier. Son API est décrite dans `docs/backend.md` (l'ancien `README.md`, auquel renvoie `consignes.md`).
- `Assets/Museum/Artworks/` : nos œuvres et leur catalogue, `MuseumCatalog.asset` (celui de l'enseignant reste intact), générés par **Tools > Virtual Museum > Build Artworks**. Pour ajouter un tableau : mettre l'image dans `Images/`, ajouter une ligne à `ArtworkSetup.Paintings`, relancer le menu avec la scène de travail ouverte, puis enregistrer la scène. Toute œuvre 3D va sur le socle commun (`ArtworkSetup.Pedestal`) ; les six formes de l'enseignant sont reprises dans nos prefabs, sans modifier les siens. Ne jamais changer un id : les sauvegardes s'y réfèrent.
- `Assets/Museum/Scenes/Sandbox_Maquette.unity` : la scène de travail de l'application (atelier, plan, ascenseur, musée).
- `Assets/Scenes/VirtualMuseum.unity` : la scène de l'APK, copie de la scène de travail. Avant un build, y recopier `Sandbox_Maquette.unity` si elle a changé (`EditorSceneManager.SaveScene` avec `saveAsCopy`, pour garder le GUID). `MuseumSceneTests` impose qu'elle soit la seule scène des Build Settings.

## Règles du code

- Le modèle rend des copies : modifier `Data` ou `GetRoom()` n'a aucun effet, tout passe par `backend.Api`. Pendant un glissement on n'affiche qu'un aperçu ; l'API est appelée une seule fois, au relâchement.
- `MuseumView` affiche les mêmes données à toutes les échelles et réconcilie les vues par id. Garder des ids plutôt que des références à une `RoomView`, qui peut être détruite.
- La gâchette (index) est le seul bouton de l'application, pour cliquer et pour saisir. Passer par `TriggerRouter`, `Clickable` et `DragHandle` ; le grip ne fait rien.
- Tout son et toute vibration passent par `Feedback.Play(Cue.…)` ; les effets sont décrits dans `CuePalette`. Une action = un seul effet : jouer le plus précis d'abord (`CueGate`). Un message rouge (`Maquette.Toast(…, true)`) joue déjà le refus.
- Côté visiteur, aucun texte flottant : tout texte appartient au décor (cartel, plan mural) et peut être masqué par les objets. Utiliser `UiKit` et le shader `Museum/WorldText`.
- Les calculs purs vont dans `Scripts/Model/` (ou une classe statique comme `ElevatorGeometry`), sans accès à la scène, avec un test EditMode.
- Commentaires et identifiants en anglais ; textes affichés, docs et messages de commit en français.

## Unity

- L'éditeur est souvent ouvert sur ce projet : le piloter avec le skill `unity-cli` plutôt que d'éditer à la main les fichiers `.unity`, `.prefab` ou `.asset`.
- Tout fichier ajouté, déplacé ou supprimé dans `Assets/` l'est avec son `.meta`.
- Une variante de shader activée seulement par le code (`EnableKeyword`) est retirée de l'APK : il faut un matériau dans `Assets/` qui l'utilise, comme `Resources/IconCutout.mat`.
- Une compilation réussie ne valide pas une interaction : dire ce qui reste à essayer au casque.

## Fiabilité des docs

En cas de désaccord, le code fait foi. `interactions.md` garde les décisions de conception, avec ses écarts connus en tête. `docs/mode-visiteur.md` décrit l'implémentation du mode Visiteur. `docs/plan-maquette.md` et `docs/todo-maquette.md` datent du début du projet : leurs cases et leurs noms de classes ne reflètent pas l'état actuel.
