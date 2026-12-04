# Bug du bouton B0 (en bas à gauche) dans la version web

## En résumé

Dans la version web (WebGL, GitHub Pages) jouée sur la table cocktail, le bouton **B0**
(le bouton de **gauche du joueur du bas**, PLAYER 04 jaune / poisson-clown) se déclenchait
**à chaque appui sur n'importe quel bouton de la table**.

La cause était dans le **Table Cocktail Toolkit** (`Packages/com.mmi.table-cocktail/Runtime/Table.cs`),
pas dans le code du jeu. Le correctif est fait dans `Table.GetControl`.

---

## 1. Ce qu'on a vu en jeu

Retour de playtest sur la table, version web :

> Le joueur avait assez de pièces, mais les cartes s'affichaient et ne pouvaient pas être
> sélectionnées, et c'était indiqué « TROP CHÈRE ».

Le problème ne touchait que **PLAYER 04 (jaune, en bas)**.

## 2. Ce qu'on a vérifié et écarté

- **La boutique** (`GameDirector.Malus.cs`) : le code est le même pour les 4 joueurs.
  Rien ne traite le joueur du bas différemment.
- **Les pièces** : le nombre affiché et celui utilisé pour acheter viennent du même tableau `coins[]`.
  Si le jeu dit « TROP CHÈRE », c'est qu'un bouton visant une carte trop chère a vraiment été lu.
- **Le mapping place → boutons** (`TablePlayerInput`, `Playfield.SeatOf`, `Table.ButtonOf`) :
  le bas = B0, B1, B2 (gauche, milieu, droite), comme prévu.

Le problème venait donc de la **lecture des boutons**, et seulement en **WebGL**.

## 3. La cause

### Comment le toolkit trouvait les boutons

La table est vue par le navigateur comme un joystick USB avec 12 boutons (B0 à B11).
`Table.GetControl` cherche, pour chaque bouton Bx, le contrôle Unity correspondant.
Avant le correctif, il faisait :

```csharp
for (int i = 0; i < ButtonCount; i++)
{
    // Joystick HID générique : "trigger" pour le 1er bouton, puis "button2", "button3"...
    arr[i] = device.TryGetChildControl<ButtonControl>("button" + (i + 1));
    if (arr[i] == null && i == 0)
        arr[i] = device.TryGetChildControl<ButtonControl>("trigger");
}
// WebGL : le navigateur nomme les boutons "Button 1", "Button 2"...
foreach (var c in device.allControls)
{
    ...
    if (k >= 1 && k <= ButtonCount && arr[k - 1] == null) arr[k - 1] = bc;
}
```

### Ce que fait Unity en WebGL

En WebGL, l'Input System crée le joystick lui-même
(`com.unity.inputsystem/.../Plugins/WebGL/WebGLSupport.cs`) :

```csharp
for (var button = 0; button < capabilities.numButtons; button++)
    builder.AddControl($"Button {button + 1}")   // "Button 1", "Button 2"... avec un espace
        .WithLayout("Button") ...

builder.AddControl("Trigger")
    .WithLayout("AnyKey")     // ← « n'importe quel bouton »
    .IsSynthetic(true)
    .WithSizeInBits((uint)(32 * capabilities.numButtons)) ...  // couvre TOUS les boutons
```

Il y a donc un contrôle **`Trigger` synthétique, de type `AnyKey`**, qui est enfoncé dès
qu'**un bouton quelconque** du joystick l'est.

### L'enchaînement

1. Pour B0, le toolkit cherche `"button1"`. En WebGL le bouton s'appelle `"Button 1"` (avec un espace) :
   **pas trouvé**.
2. Il se rabat alors sur `"trigger"` et trouve **le `Trigger` synthétique « n'importe quel bouton »**.
3. La deuxième boucle, prévue pour les noms WebGL, ne remplit que les cases vides.
   Comme `arr[0]` est déjà rempli, **`"Button 1"` n'est jamais utilisé**.
4. Résultat : **B0 = « n'importe quel bouton de la table »**.

Les autres boutons (B1 à B11) n'étaient pas touchés : pour eux, la recherche par `"buttonN"`
échouait aussi, mais sans repli sur `trigger`, et la deuxième boucle les trouvait correctement.

### Pourquoi « TROP CHÈRE »

Dans la boutique, `TickShop` teste les boutons dans l'ordre 0, 1, 2 et s'arrête au premier appuyé :

```csharp
for (int b = 0; b < 3; b++)
    if (activeInput.GetLaneDown(p, b)) { OnShopButton(p, b); break; }
```

Quand PLAYER 04 appuyait sur son bouton du **milieu** ou de **droite**, B0 était **aussi** vu
comme appuyé, et testé en premier. Le jeu choisissait donc toujours **la carte de gauche**.
Si elle était trop chère, on avait « TROP CHÈRE », quel que soit le bouton pressé.
Et les appuis **des autres joueurs** déclenchaient aussi la carte de gauche de PLAYER 04.

## 4. Ce qui était lié (tout ce qui lit B0)

Le même bug touchait tout ce qui lit le bouton de gauche du joueur du bas, en version web :

| Moment du jeu | Effet du bug |
|---|---|
| **Boutique** | Carte de gauche toujours choisie, d'où « TROP CHÈRE » ; un appui d'un autre joueur pouvait aussi la choisir. |
| **Choix de la cible** | Cible « à gauche » choisie à la place de celle visée. |
| **Rythme (niveaux)** | Appuis fantômes sur la **ligne gauche** de PLAYER 04 à chaque appui d'un autre joueur, donc des « RATÉ ! » : points perdus, combo et série de parfaits remis à zéro. |
| **Choix du mode** (branche `prototypeavecpersos`) | Le bouton 1 du joueur du bas = « 2 joueurs » : n'importe quel appui sur la table aurait lancé le mode 2 joueurs. Ce cas n'existait pas encore au moment du bug, et il est couvert par le correctif. |

Ce n'était **pas** un problème de câblage de la table, ni du code de la boutique.

## 5. La correction

Fichier : `Packages/com.mmi.table-cocktail/Runtime/Table.cs`, méthode `GetControl`.

```csharp
arr = new ButtonControl[ButtonCount];
// Boutons nommés "button2", "button3"... (joystick HID) ou "Button 1", "Button 2"... (WebGL).
foreach (var c in device.allControls)
{
    if (c is not ButtonControl bc || c.synthetic || c is AnyKeyControl) continue;
    var n = c.name.Replace(" ", "").ToLowerInvariant();
    if (!n.StartsWith("button") || !int.TryParse(n.Substring(6), out int k)) continue;
    if (k >= 1 && k <= ButtonCount && arr[k - 1] == null) arr[k - 1] = bc;
}
// Joystick HID générique : le 1er bouton s'appelle "trigger".
// En WebGL, "Trigger" est un contrôle synthétique « n'importe quel bouton » (AnyKey) :
// le prendre pour B0 ferait réagir le bouton gauche du joueur du bas à chaque appui sur la table.
if (arr[0] == null)
{
    var t = device.TryGetChildControl<ButtonControl>("trigger");
    if (t != null && !t.synthetic && t is not AnyKeyControl) arr[0] = t;
}
```

Ce qui change :

1. **Les vrais noms de boutons d'abord** : on parcourt tous les contrôles et on prend ceux nommés
   `buttonN` / `Button N`. En WebGL, B0 reçoit donc bien `"Button 1"`.
2. **On ignore les contrôles synthétiques et `AnyKey`** : un contrôle « n'importe quel bouton »
   ne peut plus jamais être pris pour un bouton précis.
3. **`trigger` n'est plus qu'un dernier recours**, et seulement si c'est un vrai bouton.
   C'est le cas d'un joystick HID en build PC, où le premier bouton s'appelle `trigger`.

Il n'y a rien à changer dans le jeu (`TablePlayerInput`, boutique, rythme) :
tout passe par `Table.GetSeatButtonDown`, qui lit maintenant le bon bouton.

## 6. État actuel et à faire

- [x] Correctif écrit, compile dans l'éditeur.
- [ ] **Refaire le build WebGL** (menu `TempOctopus > Build WebGL`) et **le redéployer sur GitHub Pages** :
      la version en ligne a encore le bug tant qu'elle n'est pas reconstruite.
- [ ] **Tester sur la table** avec PLAYER 04 :
  - boutique : chaque bouton choisit bien sa carte (gauche, milieu, droite) ;
  - un appui d'un autre joueur ne fait rien chez PLAYER 04 ;
  - pendant un niveau, pas de « RATÉ ! » sur la ligne gauche de PLAYER 04 quand les autres jouent ;
  - écran de choix du mode : bouton 1 = 2 joueurs, 2 = 3 joueurs, 3 = 4 joueurs.
- [ ] Vérifier aussi une build PC (non WebGL) sur la table si on en utilise une :
      le repli sur `trigger` y est conservé, mais il n'a pas été testé sur la table.
- [ ] Le toolkit est partagé (`com.mmi.table-cocktail`) : signaler le correctif à son auteur,
      pour que les autres jeux qui l'utilisent en WebGL en profitent.

La cause a été trouvée en lisant le code de l'Input System (`WebGLSupport.cs`) et du toolkit.
Le correctif n'a pas encore été vérifié sur la vraie table.
