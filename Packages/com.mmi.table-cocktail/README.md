# Table Cocktail Toolkit

Kit Unity pour tous les jeux de la table cocktail MMI : lecture des 12 boutons et du joystick de façade,
testeur de boutons, et raccourci pour quitter n'importe quel jeu.

## La table

Numérotation identique à [gamepadtester](https://hardwaretester.com/gamepad), de B0 à B11.
Chaque joueur a 3 boutons, lus de gauche à droite depuis sa place (slot 0, 1, 2).

| Place (`Seat`) | Boutons | Couleur |
|---|---|---|
| `Bottom` (bas de l'écran, devant le joystick) | B0 B1 B2 | rouge |
| `Left` | B3 B4 B5 | bleu |
| `Top` | B6 B7 B8 | rouge |
| `Right` | B9 B10 B11 | bleu |

**Joystick de façade**, sous les boutons rouges du bas : AXIS 0 = -1.

## Installer dans un projet Unity

1. Copie le dossier `com.mmi.table-cocktail` dans le dossier `Packages/` du projet
   (à côté de `manifest.json`). Unity l'installe tout seul, et il voyage avec le dépôt Git.
2. Le kit utilise l'Input System. S'il n'est pas déjà là, Unity l'installe.
   Vérifie ensuite **Edit > Project Settings > Player > Active Input Handling** :
   « Input System Package (New) » ou « Both ».

## Tester la table

- **Dans Unity** : menu **Table Cocktail > Ouvrir le testeur de boutons**, puis **Play**.
- **Sur le PC de la table, sans Unity** : menu **Table Cocktail > Construire le testeur (.exe Windows)**.
  Le programme est créé dans `Builds/TableTester/`. Copie tout ce dossier sur le PC de la table
  et lance `TableTester.exe`.

Appuie sur chaque bouton : il s'allume et son compteur monte, jusqu'à **12/12** en haut.
Pousse le joystick : la barre dorée s'allume.
Quitter : **Échap**, ou maintenir le joystick 5 secondes. **R** remet les compteurs à zéro.

Si un bouton ne répond pas, la ligne « Enfoncé maintenant » donne le nom Unity du bouton réellement appuyé.

## Utiliser la table dans son jeu

```csharp
using TableCocktail;

void Update()
{
    // Par numéro de bouton (B0 à B11)
    if (Table.GetButtonDown(4)) { /* ... */ }

    // Par joueur : slot 0 = gauche, 1 = milieu, 2 = droite, depuis sa place
    if (Table.GetSeatButtonDown(Seat.Top, 0)) { /* bouton de gauche du joueur du haut */ }

    // N'importe quel bouton
    int b = Table.AnyButtonDown();          // -1 si aucun
    if (Table.AnySeatButtonDown(Seat.Left)) { /* le joueur de gauche a appuyé */ }

    // Joystick de façade
    if (Table.JoystickPressed) { /* poussé */ }
}
```

Toutes les fonctions :

| Fonction | Rôle |
|---|---|
| `GetButton(b)` · `GetButtonDown(b)` · `GetButtonUp(b)` | bouton Bx enfoncé · vient d'être pressé · vient d'être relâché |
| `GetSeatButton(seat, slot)` (+ `Down`, `Up`) | pareil, par joueur et position |
| `AnyButtonDown()` · `AnySeatButtonDown(seat)` | un bouton quelconque |
| `JoystickHeld` · `JoystickPressed` · `JoystickReleased` | joystick de façade |
| `GetAxis(0)` · `GetAxis(1)` | valeur brute des axes, de -1 à 1 |
| `ButtonOf(seat, slot)` · `SeatOf(b)` · `SlotOf(b)` | conversions numéro ↔ place |
| `IsRed(seat)` · `SeatName(seat)` · `ReadingRotation(seat)` | couleur, nom, rotation Z pour qu'un texte soit lisible depuis une place |
| `IsConnected` | une table est branchée |

## Sans la table

Le clavier remplace la table (en plus d'elle), pour développer chez soi :

| Place | Touches (AZERTY) |
|---|---|
| bas | 1 2 3 |
| gauche | A Z E |
| haut | 7 8 9 |
| droite | U I O |
| joystick | Retour arrière |

Pour le couper : `Table.KeyboardFallback = false;`

## Quitter n'importe quel jeu

Dans tous les jeux qui ont le kit, **maintenir le joystick 2 secondes ferme le jeu**. Rien à faire,
c'est automatique.

Pour régler ce comportement : menu **Table Cocktail > Ajouter les raccourcis du joystick à la scène**,
puis dans l'Inspector du `TableShortcuts` :

- `Quit On Hold` / `Hold Seconds` : quitter en maintenant, et combien de temps
- `Scene On Push` : scène chargée quand on pousse puis relâche le joystick (ex. le menu du jeu)
- `On Joystick Push` : action appelée quand on pousse puis relâche (lancer une partie, pause...)
