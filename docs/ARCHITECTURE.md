# Architecture

## Choix techniques
- **C# / .NET 8, WPF**. L'appli est publiée en un seul `.exe` autonome (`win-x64`, `PublishSingleFile`, `SelfContained`) et compilée sur Linux grâce à `EnableWindowsTargeting`.
- **Cœur** (`Sor4.Core`, `net8.0`, sans interface). Il regroupe les formats, les réglages, la sauvegarde, les mods, le catalogue et les joueurs, et il est testé par des tests unitaires sous Linux.
- **Interface** (`Sor4.App`, `net8.0-windows`, WPF). Elle ne contient aucune logique de fichiers : tout passe par `ModStudio`.
- **Tests réels** : à faire sur un PC Windows, dans une copie du jeu, jamais sans sauvegarde.

## Structure du code

```
SOR4ModStudio.sln
├── src/Sor4.Core/
│   ├── Formats/      BinaryStrings (entier 7 bits + UTF-16LE), Bigfile, ProtoTree, ScaledInt, TextureTable
│   ├── Tweaks/       CharacterCatalog (jouables, champs connus), Tweaks (ITweak, WeaponPickupTweak,
│   │                 ZanWeaponTweak, HealthTweak, TweakSettings, TweakEngine)
│   ├── Game/         GameLocator (Steam, registre, bibliothèques ; abstractions testables), BackupManager,
│   │                 FileUtil (SHA-256, écriture atomique, builds connus, processus SOR4, AppPaths), GameLauncher
│   ├── Mods/         ModLibrary (import .zip/.7z/.rar, classement des fichiers, images PNG, compatibilité)
│   ├── Textures/     TextureCodec (PNG ↔ XNB ↔ DEFLATE), TextureMatcher + TextureIndex (image → texture du jeu)
│   ├── Catalog/      GameBananaClient (API v11, téléchargement avec progression), NexusMods
│   ├── Players/      IniDocument (INI préservant les lignes), Roster, PlayerPlanner, RageBotsConfig
│   └── ModStudio.cs  Orchestration : état, base, application des réglages, mods, joueurs, restauration
├── src/Sor4.App/     App, MainWindow (navigation, voile « occupé », glisser-déposer), Ui (fabriques),
│                     ThemedDialog (boîtes de dialogue au thème), Pages/ (Accueil, Mods, Joueurs, Réglages + Aide)
├── tests/Sor4.Core.Tests/   xUnit ; Fixtures/ (JSON GameBanana réels réduits, SoR4Bots.ini, mod_test.7z,
│                            mods_textures_chemins.txt = chemins seuls de 4 vrais mods de textures)
├── tools/research/bigfile_probe.py   sonde Python de recherche
└── assets/branding/  logo.svg, banner.svg
```

## Formats constatés (vérifiés sur les vrais fichiers, build Steam 10813006)

### `data/bigfile`
- Le fichier est un **flux DEFLATE brut**, sans en-tête zlib (`DeflateStream`). Une fois décompressé (74 463 279 octets), il contient :
  - `int32 LE` nombre d'entrées (24 326) ;
  - puis, pour chaque entrée : chaîne `typeName`, chaîne `name`, `int32 LE` taille, et `taille` octets de payload protobuf.
- **Chaîne** : longueur en octets codée en entier 7 bits (style `Write7BitEncodedInt`), suivie du texte en UTF-16LE.
- 29 types sont présents, dont SpriteData (22 513), CharacterData (237), AnimatedSpriteData, PickupData, LevelData, GameplayConfigData (`gameplayconfig`), SurvivalConfigData, LocalizationData…
- Certains noms apparaissent en double (même type et même nom) : l'ordre des entrées est donc conservé tel quel.
- **Garanties testées** :
  - relire puis réécrire le flux décompressé donne un résultat identique à l'octet ;
  - après recompression, la relecture est identique (les octets DEFLATE eux-mêmes peuvent différer).

### Payloads protobuf (sans schéma)
- `ProtoMessage` / `ProtoField` forment un arbre générique (numéro de champ, type de codage, valeur). Les sous-messages sont décodés à la demande, l'ordre des champs est conservé, et un champ non modifié garde ses octets d'origine.
- Seuls les champs modifiés sont ré-encodés, et la longueur des messages parents est recalculée.
- Le jeu encode explicitement les valeurs par défaut (par exemple un booléen à 0). L'arbre les conserve.
- **ScaledInt** : message dont le champ 1 (varint) vaut `valeur × 65536`. Une valeur négative est un int32 en complément à deux étendu sur 64 bits. Exemple : vie 100 → `{1: 6553600}`.

### CharacterData des personnages jouables
- Noms : `characters/sorN_playables/chrsorN…` (21 personnages). Les entrées contenant `special` ou `ultra` sont exclues : ce sont des sous-personnages.
- `9.1` = vie max (ScaledInt), 100 pour tous.
- `134` = peut ramasser les armes (booléen). Il vaut 0 pour Roo et Shiva (SOR3) ; un champ absent compte comme « faux ».
- `135.1` = arme remplacée au ramassage (référence vers un PickupData) : `objects/pickup_zan_ball` pour Dr Zan, vide pour les autres.

### GameplayConfigData `gameplayconfig`
- Contient des sous-messages de type « niveau de difficulté » :
  - 1 = vies en mode histoire ;
  - 4.1 = multiplicateur de vie de l'IA ;
  - 6 = étoiles de départ ;
  - 13 = vies en arcade ;
  - 18.1 = multiplicateur de dégâts de l'IA.
- Seuls les sous-messages 151 et 170 correspondent de façon sûre. Les dégâts ne font **pas** partie de la v0.1 (phase 4).

### `texture_table*`
- C'est une suite d'entrées `{ chaîne nom, int64 LE position, int32 LE taille }`, qui pointent dans `textures*` (même suffixe). Chaîne = longueur en octets (entier 7 bits) + UTF-16LE. Noms sans extension, par exemple `animatedsprites/sor1/playables/sprsor1blaze/sor1_blaze001`. Aucun nom n'est commun à deux tables.
- La première entrée est `blank`, en position 0, de taille 76.
- `TextureTable.ToBytes()` réécrit une table à l'identique (aller-retour testé).

  | Table | Nombre d'entrées | Fin de la zone utilisée (`max(position + taille)`) |
  |---|---|---|
  | `texture_table` | 13 721 | 2 881 407 807 (= taille de `data/textures`) |
  | `texture_table02` | 10 772 | 1 149 470 307 |
  | `texture_table08` | 1 309 | 11 250 355 |

### Textures dans `textures*`
- Chaque texture est un flux **DEFLATE brut** (sans en-tête zlib) contenant un fichier **XNB** :
  `"XNB" 'w'`, version 5, drapeaux 0, uint32 taille totale du XNB, entier 7 bits nombre de lecteurs = 1,
  chaîne 7 bits UTF-8 `Microsoft.Xna.Framework.Content.Texture2DReader`, int32 version 0, 7 bits ressources partagées 0,
  7 bits index de type 1, int32 format 0 (`Color`), int32 largeur, int32 hauteur, int32 niveaux de mip 1,
  uint32 taille des données = largeur × hauteur × 4, puis les pixels **RGBA 8 bits à alpha prémultiplié**. En-tête : 85 octets.
- Exemple vérifié : `sor1_blaze001`, 276 × 366, 61 317 octets compressés, XNB de 404 149 octets ; aucun pixel avec r, g ou b > a.
- `TextureCodec` : PNG (StbImageSharp) → RGBA → prémultiplication → XNB → DEFLATE, et l'inverse pour l'aperçu et les tests. Relire puis reconstruire le XNB d'une vraie texture redonne exactement les mêmes octets.

### `x64/SoR4Bots.ini` (mod tiers Rage Bots)
- Section `[Bots]` : `PnBot` (0/1), `PnCharacter` (nom Rage Bots, par exemple `Shiva`, `Roo_SOR3`, `DrZan_SOR3`), `PnColor` (`Default` ou un numéro) et `PnAggression` (`Low`, `Normal` ou `High`), pour n = 2 à 4. Le bot J3 a besoin du bot J2, et le bot J4 du bot J3.
- Section `[Brain]` : `BotSkill` (0 = Facile, 1 = Normal), `UsePickups`, `WeaponThrows`, `UseSpecials`, `FoodLifePercent`…
- `IniDocument` garde chaque ligne avec sa propre fin de ligne. Sans modification, l'aller-retour est identique à l'octet ; modifier une clé ne change que sa ligne.

## Dossier du jeu et sécurité
- **Détection** : `HKCU\Software\Valve\Steam\SteamPath`, puis les chemins par défaut, puis `steamapps\libraryfolders.vdf` (clé `path`), puis `steamapps\common\Streets of Rage 4`. Le build est lu dans `appmanifest_985890.acf`.
- **Fichiers gérés** : seulement ceux que l'appli écrit (`data\bigfile`, fichiers des mods actifs, `data\texture_table*` et la fin ajoutée de `data\textures*`, `x64\SoR4Bots.ini`). Les autres fichiers ne sont jamais modifiés : `x64\SDL2.dll` (proxy Rage Bots), `SDL2_real.dll`, `data\bigfile_rep8_18163_backup`, etc.
- **Sauvegarde** : avant la première modification d'un fichier, il est copié dans `%LOCALAPPDATA%\SOR4ModStudio\sauvegardes\<build>\`, avec `manifeste.json` (chemin, sha256, taille, date). Les fichiers ajoutés par l'appli sont aussi notés, pour pouvoir les supprimer à la restauration.
- **Référence « jeu d'origine »** : une copie `data\bigfile_*backup` laissée par un autre outil est proposée si elle est lisible. Elle est marquée « vérifiée » si son SHA-256 correspond au jeu d'origine connu pour ce build. Elle est copiée, jamais modifiée.
- **Écriture** : passage par un fichier temporaire `.sor4ms.tmp`, remplacement atomique, puis contrôle SHA-256. L'appli refuse d'écrire si le processus `SOR4` tourne.
- **Application des réglages** : elle part **toujours** du bigfile de base choisi (sauvegarde d'origine, référence vanilla, ou bigfile du mod actif), applique les réglages, écrit, puis relit le fichier pour vérifier.

## Mods
- Bibliothèque dans `%LOCALAPPDATA%\SOR4ModStudio\mods\<id>\`, avec un `mod.json` par mod.
- Import : `.zip` avec `System.IO.Compression`, `.7z` et `.rar` avec **SharpCompress 1.0.0 (licence MIT)**.
- Classement des fichiers :
  - `bigfile` ;
  - `texture_table*` et `textures*` ;
  - tout ce qui est sous `data/` ;
  - tout ce qui est sous `x64/`, ainsi que `SDL2.dll`, `SDL2_real.dll` et `SoR4Bots.ini` ;
  - le reste est ignoré, et les chemins en `..` sont refusés.
- Plusieurs mods « bigfile » actifs : ils sont combinés (voir « Combinaison de mods »). Les autres mods cohabitent s'ils ne remplacent pas les mêmes fichiers.
- Désactiver un mod restaure ses fichiers depuis les sauvegardes, puis réécrit le bigfile si nécessaire.

## Mods de textures (archives de PNG)
- **Import** : les `.png` qui ne sont pas des fichiers du jeu sont copiés dans `mods/<id>/images/NNNN.png` (nom neutre), avec leur chemin d'origine et leur SHA-256 dans `mod.json`.
- **Correspondance** (`TextureMatcher`, `TextureIndex` = noms de toutes les tables) : chemin normalisé (minuscules, `/`, sans extension), puis
  1. une entrée correspond si son nom se termine par le chemin relatif de l'image, en retirant un à un les dossiers de tête de l'archive ;
  2. sinon nom de fichier unique dans le jeu ;
  3. sinon dossier du jeu « apparenté » à un dossier de l'archive (inclusion du nom ou d'un mot significatif, numéros de version ignorés) ;
  4. sinon même dossier du jeu que les autres images du même dossier de l'archive.
  Une image encore ambiguë n'est pas installée. Choix manuel : `ModInfo.TextureTarget` = dossier du jeu ; on cherche alors `cible/<chemin relatif>` en retirant les dossiers de tête.
- **Mesures sur 4 vrais mods GameBanana** (tables du build 10813006) : Nora (`sor4nora.zip`) 53/53 images reconnues (+ 1 lisez-moi ignoré), Axel SoR1 HD (`spsor1axel_-_v8.rar`) 46/46, Roo SOR3 (`sor3roo.rar`) 125/125, Shiva v5 (`shiva_v5.zip`) 0/60 automatiquement (60 ambiguës : `shiva001` existe dans `sprsor2shiva`, `sprsor3shiva` et `sprsor3shiva_jp`) puis 60/60 après choix manuel du dossier.
- **Installation : ajout + troncature** (`ModStudio.RebuildTextures`).
  1. Première fois pour une table : `BackupManager.EnsureTextureOrigin` sauvegarde `texture_table*` (quelques Mo) et note dans `manifeste.json` (`TextureOrigins`) la longueur et le SHA-256 de `textures*` (lecture complète avec progression). Si le fichier est plus long que `max(position + taille)` de la table, il a été modifié par un autre outil : cet état devient « l'origine » (`ModifiedBeforeUs`) et c'est signalé.
  2. Reconstruction : `textures*` est tronqué à la longueur d'origine, puis les textures de **tous** les mods de textures actifs (ordre de la bibliothèque, le plus récent gagne, conflits listés) sont **ajoutées à la fin** ; les positions/tailles sont changées dans la table d'origine, écrite ensuite par fichier temporaire + remplacement atomique. Les données sont écrites avant la table : une interruption laisse une table valide.
  3. Plus aucun mod sur un fichier : troncature à la longueur d'origine, contrôle du SHA-256, puis restauration de la table.
  4. « Revenir au jeu d'origine » (`RestoreAll`) tronque tous les `textures*` notés, vérifie leur SHA-256, puis restaure les tables comme les autres fichiers.
- Les mods de textures n'utilisent pas le bigfile : ils cohabitent avec un mod « bigfile » et les réglages maison. Ils sont exclusifs avec un mod qui remplace `texture_table*`/`textures*` en entier.

## Joueurs
- La vie et les armes sont stockées par **personnage** dans le bigfile. `PlayerPlanner` transforme les choix des joueurs en réglages par personnage. En cas de conflit, le plus petit numéro de joueur l'emporte, avec un avertissement.
- `TweakSettings.HealthByCharacter` remplace le multiplicateur global pour les personnages concernés.

## Catalogue
- **GameBanana API v11**, sans clé ; User-Agent `SOR4ModStudio/0.1.0`.
  - Liste : `Mod/Index?_nPerpage=20&_nPage=N&_aFilters[Generic_Game]=8173&_sSort=Generic_MostDownloaded|Generic_Newest|Generic_MostLiked`.
  - Recherche : `Util/Search/Results?_sModelName=Mod&_sOrder=best_match&_idGameRow=8173&_sSearchString=…&_nPage=N` (15 résultats par page). `Mod/Index` ignore `_sSearchString`.
  - Fiche : `Mod/{id}/ProfilePage` → `_aFiles[]` (`_sFile`, `_nFilesize`, `_sDownloadUrl`).
  - Téléchargement : `HttpClient` en flux, avec suivi des redirections, progression et fichier `.part`.
- **Nexus Mods** (sans Premium) : ouverture de la page, puis import manuel de l'archive (glisser-déposer accepté). Les liens `nxm://` viendront en phase 3.

## Combinaison de mods (0.3.6)

`Mods/BigfileMerger.cs` fait une fusion à trois voies : jeu d'origine, résultat en cours, mod suivant.

- **Ressource** : repérée par type, nom et rang (le jeu contient des doublons). Changée par un seul mod, elle est reprise telle quelle ; changée par plusieurs, elle est fusionnée champ par champ sur l'arbre protobuf.
- **Faux changements** : les outils de mods retirent les valeurs vides et changent l'ordre des champs. La comparaison se fait sur une forme normalisée qui ignore les deux.
- **Listes** : plus longue suite commune avec l'origine ; ajouts, retraits et modifications des deux côtés sont gardés.
- **Désaccord** : le dernier mod de `State.ActiveMods` l'emporte, et `MergeReport` le note. `ModStudio.MakePriority` change l'ordre.
- **Refus** : un mod à qui il manque des ressources du jeu d'origine vient d'une autre version (`BigfileMerger.Refusal`).
- **Origine** : référence importée, sinon sauvegarde. Si le build est connu et que la sauvegarde ne correspond pas, une copie authentique est cherchée dans `data` (lecture seule) et doublée dans `origine/`.
- **Copie gardée** : dossier `fusion/`, clé calculée sur l'origine, les mods, leur ordre et `BigfileMerger.Revision` (à augmenter si le résultat change).
- La combinaison est préparée avant toute écriture dans le jeu.

## Liens Nexus Mods (0.3.8)

- `Catalog/NexusMods.cs` : `NexusLink.Parse` (liens `nxm://`) et API officielle v1. La clé du lien n'est jamais écrite dans le journal.
- `NexusLinks.cs` (appli) : association dans `HKCU\Software\Classes\nxm`, seulement à la demande ; la commande précédente est gardée et remise au retrait. Un second lancement envoie le lien à la fenêtre ouverte par un tuyau nommé réservé au même utilisateur.
- `App.OnStartup` crée la fenêtre (plus de `StartupUri`) pour pouvoir s'arrêter avant de l'afficher.

## Recoloriage par parties (0.3.9)

- `Characters/CharacterParts.cs` (`PartModel`) attribue chaque pixel à une partie, d'après `parts.json`. Une tenue dessinée autrement a sa propre carte (`HasOwnCard` : Adam SOR1, tenues 2 à 4).
- **Ombres rétro** : la clé `_ombre` désigne la couleur foncée commune à toutes les pièces d'un dessin SOR2 ou SOR3. `SpreadShade` la donne à la pièce la plus proche.
- **Vêtements noirs** : `CharacterLook.NeedsShape` les repère ; leur relief est repris du dessin d'origine.
- **Tenues à palette** : `Characters/CharacterPalette.cs`. Image de 512 × 512, soit 64 carreaux (bleu) de 64 × 64 (rouge en largeur, vert en hauteur). On change les cases des couleurs d'origine de la partie, relevées sur 17 poses au plus.

## Personnages en plus (0.3.7)

`Characters/NewCharacter.cs` : `NewCharactersTweak` (appliqué en premier) et `NewCharacterBuilder`.

- **Données ajoutées** : `CharacterData` et `AnimatedSpriteData` sous `mes_personnages/<id>`, un `SpriteData` par image, trois sprites d'interface (portrait 397×892, case 102×280, visage 157×119) et un nom dans chaque langue de `LocalizationData`.
- **Case de sélection** : `MetaGameConfigData`, champ 1. Elle est ajoutée **en fin de liste** (la sauvegarde désigne les personnages par leur rang) et reliée à ses voisins : champ 4 à gauche, 5 à droite, 9 groupe, 11 grande case.
- **Dépendances** : toute ressource ajoutée est inscrite dans `AssetDependencyCache`, sauf celles qui n'ont aucune dépendance (image vide). Une entrée vide fait planter le jeu au démarrage.
- **Images** : exportées et recoloriées dans `personnages/nouveaux/<id>/`, puis ajoutées aux textures avec celles des cartes. Leur présence est contrôlée avant toute écriture dans le jeu.

## Personnage d'après une photo
- **Principe** : corps d'un personnage de SOR4 recoloré, tête remplacée. Le redessin complet par l'IA est écarté (pieds en trop, visage différent à chaque pose).
- `Characters/photo-axel.json` : pour chaque image, vue de la tête, sommet du crâne et menton, relevés une fois. `telle` = image laissée telle quelle ; `rien` = tête cachée, recoloration seule. `photo-blaze.json` : même principe pour Blaze, avec `centre` (tête cachée, position approchée) et `froid` (éclairage bleu : veste et cheveux non recolorés). Un autre corps demande son propre relevé.
- `PhotoHeads` : consignes, recadrage, détourage du fond vert, repères des têtes dessinées. La vue de trois quarts vient de la photo ; les quatre autres viennent de ce dessin, pour garder le même visage. Une consigne ne cite que ce que la personne porte : citer « sans lunettes » en fait apparaître. `MatchColors` reprend la peau et les cheveux sur les têtes dessinées : l'éclairage de la photo les fausse, et le corps n'aurait pas la couleur du visage. `Tint` recolore les têtes quand la peau ou les cheveux sont changés à la main. `PhotoSave` garde têtes et couleurs dans le dossier du personnage (`photo/`), jamais la photo, pour les modifier après la création.
- `PhotoCharacter.Paint` : recoloration, effacement des cheveux et du bandeau d'Axel, pose de la tête, cou redessiné, nettoyage. `PixelMask` : opérations sur les masques.
- `PhotoCharacter.Axel.cs` (1.0.2) : raccord du corps d'Axel. `Necked` prolonge le cou dessiné avec la tête ; `Join` le glisse sous le col, referme la veste derrière la nuque et refait le trait noir. Depuis la 1.0.3, `thick` ajoute un cou large derrière la tête, qui est décalée vers la nuque (`rear`) et vers le bas (`sink`) ; les vues penchées gardent leurs repères. `Collar` étend cette peau jusqu'à la veste, sauf sous le ruban ; `own` garde le relief du cou d'Axel ; `tilt` incline les vues de trois quarts de 9° et la mâchoire est retracée à la limite du cou ; une tête qui dépasserait le haut de l'image descend.
- `Pose.Recolor` (1.0.4) : ce qui est tissu et non peau sur le corps d'Axel. Trois règles après la classification par couleur moyenne : trait fin pris entre deux morceaux de tee-shirt (`between`), brun terne contre le tissu (`dull`, saturation moyenne < 0,86 ; la peau du jeu est au-dessus de 0,9), tache entièrement entourée de tissu (`inside`).
- `PhotoCharacter.DrawingRevision` (1.1.0) : à augmenter quand le dessin des personnages change. Chaque personnage garde son numéro dans `dessin.txt` ; `PhotoSave.Outdated` le compare et la page propose la mise à jour. `ModStudio.ReplaceCharacters` écrit une seule fois dans le jeu et remet les anciens en cas d'échec.
- `ShareFile` (1.3.0) : archive `.sor4partage` (`partage.json`, `tetes/*.png` ou `niveaux/<id>.jpg`, PNG si l'image a de la transparence). Le fichier reçu n'est pas de confiance : identifiants et dossiers refaits, tailles d'image lues avant décodage, valeurs contrôlées, tout ou rien. `NewMapSpec.GameArt` dit si l'image vient des décors du jeu (null = inconnu, l'utilisateur confirme). Côté interface : `ShareBox` et `CharactersPage.Partage.cs`.
- `CharacterCheck` (1.2.0) : compare chaque image peinte à celle du jeu (`Hole`, `Detached`, `Stain`). `Stain` ne vaut que pour le corps d'Axel, à la peau très saturée. `Reviewed` liste les images examinées à la main dont le petit reste est accepté : après un changement du dessin, les revoir.
- `PhotoCharacter.Mend.cs` (1.2.0) : dernière passe sur le corps d'Axel ; rend la peau effacée en trop entre un poing et le corps, comble les trous de la veste, retire les restes de ruban.
- `TwinImages` et `PartModel.ClassifyTwin` (1.7.0) : une tenue 2 à 4 reprend les parties du même dessin dans la tenue d'origine, trouvé par son nom ; rien sous 93 % de superposition. Sans dessin jumeau, `ClassifyBlack` cherche les pièces noircies.
- `ColorSave` (1.7.0) : parties et couleurs choisies pour un personnage créé sans photo, relues par « Modifier les couleurs ».
- `HeadBow` (1.7.0) : vue tête baissée tirée de la tête dessinée, contour inchangé. `DrawingRevision` 3.
- `CharacterPreview` (1.1.0) : mouvements d'un corps, avec les images du personnage créé ; une pose tenue n'est dessinée qu'une fois.
- `ModStudio.EnsureTexturesFree` (1.1.0) : contrôle avant toute écriture que les fichiers `textures*` sont libres.
- `PhotoCharacter.Blaze.cs` : corps de Blaze. Rien n'est effacé, la tête est posée devant ses cheveux recolorés. Les ombres de la peau sont des points rouges : on classe sur la couleur moyenne. Les parties sombres loin de la tête et au contact du rouge sont des panneaux de bottes, pas la veste.
- `PhotoBody` : une fiche par corps proposé (tenue, poses d'aperçu, noms des couleurs, remarque affichée). Ajouter un corps : sa fiche, son relevé `photo-<nom>.json` et sa méthode `Paint…`.
- `PhotoCharacter.Head.cs` : remplacement complet de la tête, commun à Adam, Cherry, Floyd et Shiva (membres cachés par les cheveux reliés, fond de l'ancienne tête comblé).
- `PhotoCharacter.Adam.cs`, `.Cherry.cs` (guitare laissée telle quelle), `.Floyd.cs` (bras de métal dans des images à part, non touchées), `.Shiva.cs` (cheveux et traits du corps du même bleu nuit : une mèche se reconnaît à son épaisseur ; le dos caché par la chevelure est refermé par `PixelMask.CloseDisc`).
- `installer/SOR4ModStudio.iss` (1.0) : installeur Inno Setup 7, par utilisateur (`%LOCALAPPDATA%\Programs`), pour que la mise à jour intégrée puisse remplacer l'exe. Compiler sur Windows après `dotnet publish` : `ISCC.exe /DAppVer=<version> installer\SOR4ModStudio.iss`. La publication contient les deux fichiers ; `UpdateChecker` ne prend que `SOR4ModStudio.exe`.
- `MainWindow.Navigate` coche d'abord l'entrée du menu, qui le rappelle : la page n'est construite qu'une fois. Les pages chargées en différé (`BuildAsync`) abandonnent une construction dépassée (`_turn`).
- `Tweaks/WeaponGrips.cs` et `weapon-grips.json` (0.3.12) : position de la main sur chaque image du corps de Shiva (SOR4) et de Roo (SOR3). Le point d'arme d'une image (champ 5, 100 px par unité, origine aux pieds) est la prise ; le dessin « InHand » de chaque arme est déjà décalé autour d'elle, donc un seul point sert à toutes les armes. Les points des auteurs du jeu sont gardés, sauf dans les animations « Weapon… » de Roo. Appliqué aussi aux personnages créés, qui gardent le nom des images de leur corps.
- `NewCharacter.HoldsWeapons` : au départ de Shiva, applique `ShivaHoldsWeaponsTweak` à la fiche et aux animations du personnage créé, jamais à celles du jeu.
- `AiClient.DrawLikeAsync` : `workflow = reference` dans Unsloth Studio (6 étapes, 768 × 768), image de référence chez Cloudflare. FLUX.3 ne sert pas ici : `SeamModelAsync` choisit le 9B ou le 4B.

## Menu principal : « HISTOIRE PERSO » et « NIVEAUX PERSO » (0.1.49)
- **Données** (`StoryCampaign.Write`, `StoryMenu.Apply`) : l'histoire perso est écrite dans la **campagne n° 2** de `MetaGameConfigData` (champ 14, 3e occurrence) ; les campagnes 0 (histoire d'origine) et 1 (boss) restent identiques à l'octet. Moins de 12 chapitres : complétée par les chapitres d'origine de même rang (`PadWithOrigin`). Les libellés `JOIN` / `QUIT_ONLINE_SESSION` deviennent « HISTOIRE PERSO » / « NIVEAUX PERSO », les titres des chapitres vont dans `DBG_STAGE{n}` et `CHALLENGE_NAME_2_{i}`, et le bloc `gui_main_menu_screen` est resserré (5 valeurs, seulement si le fichier est celui attendu).
- **Lancement** (`MenuPatch.LaunchPatched`) : SOR4.exe est lancé avec `-noonline` (les entrées en ligne sont alors inutilisées), puis le code ajouté (`Game/menu-patch.json`, 744 octets, intégré à l'exe) est écrit en mémoire près du module, et 8 endroits du code du jeu y renvoient (construction du menu, actions des deux entrées, flux de la campagne, titres `STAGE_` → `DBG_STAGE` pour la campagne 2). Chaque endroit est vérifié octet par octet avant écriture : sur une autre version du jeu, rien n'est écrit. Aucun fichier du jeu n'est modifié par ce patch.

## Animations et événements des cartes neuves (0.1.50)
`Levels/MapEffects.cs` ajoute aux cartes neuves des objets **du jeu**, référencés par leur chemin (aucun fichier copié) :
- **Ambiances** et **flammes** (`NewMapSpec.Ambience`, `NewMapSpec.Lights`) : `FindInDecors` reprend les objets d'un décor du jeu qui utilisent l'animation (sprite animé = champ 11, chemin en 11.12.2.1, position en pixels en 11.2 ; émetteur de particules = champ 16, position en unités flottantes en 16.1, sprite en 16.5.101.1). `BuildDecor` les ajoute comme enfants (champ 5) de l'objet `DCR`, nommés `effet_N`. La pluie (rideau de 55 sprites du niveau 3-1) est répétée sur la largeur ; les émetteurs sont posés à intervalle régulier. Une flamme garde sa lueur (enfant à champ 13) et le défilement du fond (11.3 = 1,1). Le cache des dépendances du décor reçoit l'`AnimatedSpriteData` et sa première image.
- **Événements d'étape** (`MapStop.Event`) : `LoadTemplates` relit les nœuds de 2-1 (grille `hazard_door_prison`, prisonniers placés id 0, fonctions 58 « Opening »/« Closing », fonction 2 de libération), de 1-1 (Donovan au comportement 18 « DoorBreak », fonction 4 d'activation d'un personnage placé), de 2-2 (`object_door_police_station`) et de l'arène 3 de la Survie (`hazard_flame_thrower`, sans le lien 16.7 vers la buse dessinée). `StopSection` ajoute les nœuds au groupe de l'étape et les images clés à sa vague ; les ennemis de la grille sont retirés de la vague.
- Grille (0.3.4) : clés de la frise de l'étape, en dixièmes de seconde : 0 mise en attente des prisonniers, 15 « Opening », puis la libération ; la vague est décalée de `GateLead`. L'animation d'ouverture dure 2 s, puis la grille se referme d'elle-même, même sans ordre. Le prisonnier modèle est celui du 2-1 qui sort tout droit (`LeavesStraight` : une attente, une pause, une marche de sens 3) : les autres marchent de côté ou attendent deux ordres, et restaient enfermés ailleurs que dans leur cellule. Sa distance de réveil par le joueur est mise à 0.
- Pluie (0.3.2) : `MapEffects.RainCurtains` pose les sprites `rain_000x` (208 x 2 412 px, ancrés au centre) tous les 125 px sur toute la largeur, centrés sur la hauteur de la carte ; les positions du niveau 3 (sous le bas de la carte, caméra qui descend) ne sont plus reprises.

## Animations choisies automatiquement et supports dessinés (0.1.51)
- `MapEffects.SuggestAmbience/SuggestLights/SuggestEvent` choisissent d'après la description du lieu (mots entiers, français et anglais) ; `AssignEvents` place 0 à 2 événements, jamais sur la première étape ni sur celle de l'adversaire de fin. `StoryGenerator.FillEffects` les remplit pour chaque idée de niveau (plus d'événements en fin d'histoire) ; `ParseDesign` lit `ambience`, `flames` et `events` de l'IA de conception et complète ce qui manque.
- `NewMapSpec.AutoLights` : flammes automatiques. `MapSupports.Effective` calcule les flammes réelles (à la main + automatiques, chandelier = 3 bougies) ; `MapSupports.Paint` peint les supports (petit moteur anticrénelé : formes à contour d'encre, dégradé, grain, hachures, ombre, lueur) dans l'image au moment de `BuildTextures`. L'image rangée dans le dossier du niveau reste celle d'origine. Depuis la 0.2.1, `Paint` peint aussi l'entrée de chaque porte défoncée (`MapEffects.DoorwaysPx`, même calcul que la position de la porte via `MapEffects.DoorX`), avant les supports. Depuis la 0.2.2, il peint de même la cellule derrière chaque grille (`MapEffects.GatesPx` / `GateX`, mur teinté par la moyenne du décor). La bulle de mise à jour lit les notes de toutes les versions sautées (`UpdateChecker.Pick`) et les met en forme avec `UpdateChecker.ReadableNotes`.
- Objets au sol et pièges (0.2.3) : `MapStop.GroundItems/GroundLoot/GroundItem` et `MapStop.Trap/Traps`. `MapEffects.PlacedNodes` copie un nœud du jeu comme modèle (objet ramassable du niveau 1-2 : champ 10 = PickupData ; piège : champ 16 = HazardData, `hazard_steam_jet_up` du niveau 5-1 ou `survival/hazard_fire_jet_up` de l'arène du volcan), le pose à `GroundPlaces`/`TrapPlaces` et décale la phase des pièges (16.4) pour qu'ils jaillissent à tour de rôle. `PlacedDeps` déclare les objets dans les dépendances et `NewMapBuilder.Validate` vérifie qu'ils existent. `AssignExtras` les tire au hasard d'après le lieu (`TrapFor`).
- Décors assemblés (0.2.3) : `Levels/GameDecors.cs`. `Pieces` lit chaque DecorData de l'Histoire, trace la zone de marche (calque « walkable », polygone en virgule fixe 16.16, 1 unité = 100 px) et découpe les portions où le haut du sol ne bouge pas (±20 px) en morceaux de 3 600 px au plus. `Render` redessine un morceau : sprites fixes de tous les calques visibles (sans lumières ajoutées 11.5 ni premier plan z > 1), triés par profondeur, arrière-plans (z < 0) réduits en hauteur et rapprochés du centre de la caméra (distance 6 000 px), échelle choisie pour que la profondeur du sol tienne entre les pixels 30 et 420. `GameTextures` lit les tables `texture_table*` et les fichiers `textures*` du jeu (lecture partagée) et recolle les tuiles d'un sprite (SpriteData 1 = cadre, 2 = tuiles). Un morceau couvert à moins de 80 % (`MinCoverage`, éléments animés non redessinés) n'est pas proposé. `Assemble` met les morceaux bout à bout avec un fondu de 220 px.
- Échelle des flammes : le champ 11.3 (deux flottants) du modèle du jeu est conservé et multiplié par `MapSupports.FlameFactor` (torche × 1,2, feu ramené à 1, bougie inchangée). Les ambiances gardent l'échelle d'origine.
- Décors prêts à l'emploi : `catalogue.json` peut porter `lights` (flammes déjà dessinées, repérées une fois pour toutes) ; `StandardBackground.Lights` → `MapChoice.Lights` → `ExistingMaps.FitTo`, qui remplace alors les flammes automatiques.

## Fiabilité et suivi (0.1.56)
- `LevelsPage` est découpée en classes partielles : `LevelsPage.cs` (construction, captures), `.List` (liste, histoire perso, cochés), `.Analyse` (`DecorAnalyzer`), `.Import` (dossier, nouveau niveau, import), `.Images` (fonds), `.Editeur` (carte et étapes), `.Enregistrement`.
- `MenuPatch.CheckFile` contrôle SOR4.exe sur disque (sections PE, octets attendus ; le fichier Steam protégé les garde en clair) avant le lancement : version non prise en charge ➜ lancement normal et `MenuPatch.UnsupportedVersion`, sans `-noonline`.
- `Diagnostics.Build` (Sor4.Core) : texte du bouton « 📋 Copier le diagnostic » (❓ Aide), dossier utilisateur et clés masqués.
- `MapAnalyzer` : l'IA peut donner l'endroit d'un événement (`{"kind","x"}`), placé sur l'étape du milieu la plus proche (`MapAnalysis.Spots`).
- Mode capture : `controle.txt` liste les textes sur une ligne plus larges que leur place ; `tools/recette-captures.ps1` lance la série de captures standard sur une copie des données avant chaque publication.
- Exe unique compressé (`EnableCompressionInSingleFile`) : 71 Mo au lieu de 152.

## Assistant de création d'un niveau complet (0.1.52)
- `LevelRecipe` (Sor4.Core/Story) porte tous les choix ; `ApplyEnemies` (étapes, difficulté via `Strength`, rétro en 2e moitié, adversaire de fin, objets cassables) puis, la carte connue, `ApplyEffects` (ambiance, flammes automatiques sauf décor aux flammes dessinées, événements via `FillEffects`/`AssignEvents`).
- `Assistant.LevelWish(Name, Map, Value, Scene, Recipe, Save)` ; `LevelsPage` crée le niveau à l'arrivée puis `FinishWishAsync` prépare la carte (`UseStandardAsync`, image, `DrawAiAsync`), retire des étapes du milieu si le décor est trop court, applique les effets et enregistre (`SaveAsync`), puis rouvre le niveau. Échec de la carte : carte dessinée par le logiciel, non enregistré.
- Capture : `SOR4MS_SHOTSTEPS=niveaux@assistant-<id du décor>` crée et enregistre un niveau d'essai complet (dossier de données de test uniquement).

## Arènes de Survie créées (0.2.4)
- Modèle : un `CustomLevel` dont `NewMapSpec.Arena` = clé du lieu (`SurvivalBiome.Key`, champ 4 du lieu dans `survivalconfig`) ; `CustomLevel.IsArena`. Une seule « étape » (`Stops[0]`) porte pièges, objets au sol et ambiance ; pas d'ennemis : les vagues sont celles de la Survie. Stockage : même `LevelLibrary` et même `State.Levels` que les niveaux ; filtrées hors de 🛠️ Niveaux, de `MyStorySlots` et du `MapPool`.
- Écriture (`NewMapBuilder.WriteArena`, `Levels/NewMapArena.cs`) : image et décor comme une carte neuve (`BuildSprite`, `BuildDecor`), largeur 2 900 à 3 600 px (`FitArena`). Le LevelData copie l'arène d'origine du lieu (`ArenaTemplate` = 1re arène listée) : champs racine et **seulement le groupe « Init »** (départ, minuteur des vagues, points d'apparition champ 18, `activable_portal`, `activable_bonus`). Les autres groupes (pièges tirés au hasard, champ 20 = poids, ex. « Jets6 » : 10, « Empty » : 40) sont dessinés sur l'ancienne carte et ne sont pas repris. Les positions sont recalées linéairement du rectangle de sol de l'ancien décor (`WalkBounds` : zones « walkable », type 0) vers celui de la nouvelle carte (`ArenaWalk`). `MapEffects.PlacedNodes` ajoute objets au sol et pièges au groupe Init. Dépendances : celles de l'arène d'origine sans son décor, plus le nouveau décor et les objets posés.
- 0.2.5 : `ArenaTemplate` prend l'arène du lieu qui a le plus de nœuds hors groupe Init ; avec `NewMapSpec.GameHazards` (défaut vrai), tous ses groupes d'événements sont recopiés, positions recalées comme Init (sauf le minuteur, champ 9, laissé en place). Lance-flammes : leur buse fait partie du décor du jeu, absent des cartes créées (le feu sortait de nulle part). `MapEffects.DecorObjects` pose des copies des bases animées `flamethrower_base` du décor `NewMapBuilder.FlameThrowerDecor` (arène des gladiateurs : 6 buses, `FlameNozzles` ; étapes « lance-flammes » des niveaux : 2 par étape, `StopFlames`, à `NozzleInset` du bord pour rester à l'écran), comme simple décor : le lien 11.20 de la base et le lien 16.7 du piège sont retirés, car un piège relié à une buse ne tire plus (vu en jeu). `KeepsPlaceHazards` exclut le lieu rétro (alien SOR2 en pixels d'époque sur un décor peint). `ArenaScenes` donne 3 scènes par lieu, `ArenaHazardHint` ajoute à la demande d'image la place à laisser aux pièges (buses aux bords, ciel pour les éclairs et météores, lianes…). Toutes les demandes à l'IA sont en français.
- 0.2.6 : `NewMapBuilder.RandomArena(biome, rnd)` (scène parmi `ArenaScenes`, ambiance `AmbienceFor`, 0 à 3 objets au sol d'un genre tiré, pièges du lieu) et `ArenaName(scene)` (début de la scène, 40 caractères, coupé avant un complément). Page Survie : `RandomArenaAsync` (lieu tiré parmi `OpenBiomes`, image IA, éditeur prérempli) et `ArenaSetAsync` (une arène par lieu ouvert, chacune enregistrée dès qu'elle est prête, puis une `CustomSurvival` qui les coche toutes). `FitArenaImage` et `ArenaAiPrompt` sont partagés avec le bouton ✨ de l'éditeur. 0.2.7 : `RenameForScene` (le nom suit la scène s'il en venait, « Dojo 2 » compris) ; « 🎲 Autre scène » passe par `SetScene` et, sur une image IA, demande à repeindre (`PaintAsync`) et revient à l'ancienne scène sans nouvelle image.
- Pièges : seuls ceux d'une arène de Survie (`TrapWorksInArena` : modèle pris dans `levels/survival/…`, soit la lave). Vu en jeu : `hazard_steam_jet_up` (niveau 5-1) ne s'affiche pas en Survie.
- `survivalconfig` (`SurvivalConfig.AddArenas`) : pour chaque lieu, une entrée champ 3.1 est ajoutée par arène, copiée de la 1re entrée du lieu avec le chemin du niveau remplacé ; `ArenasOnly` retire les entrées du jeu de ce lieu. `ModStudio.WithArenas` ajoute aux réglages appliqués les arènes cochées dans la survie choisie, pour que `LevelsTweak` les écrive.
- Révision du moteur de réglages : 29.

## Netteté des images de carte (0.2.8)

- Constat mesuré sur Unsloth Studio + FLUX.2 klein 4B : 2 048 px au plus par côté en création ; l'inpainting (ajouts d'une rue, masque) rend au plus ~1 Mpx (1 552 x 656 pour 1 792 x 768 demandé) ; `init_image` sans masque passe en flux « reference » (nouvelle image, `strength` ignoré) ; pas de `hires` sur ce modèle.
- `Textures/ImageScale` : `Lanczos` (2 passes, parallèle), `Sharpen` (masque flou 3 x 3), `Tiles` (carrés de 1 024 px, recouvrement ≥ 128) et `Blend` (fondu sur 96 px, bords d'image en poids plein). `MapImage.FitHeight` et `ChainedMap.Resize` passent par Lanczos ; accentuation 0,45 si l'agrandissement dépasse 1,15.
- `AiMaps.FinishAsync` : après la chaîne locale, chaque morceau est repeint par inpainting à masque plein (`DrawFromAsync(..., width, height)`), force `HdStrength` = 0,35, puis fondu. Morceau en échec : image agrandie gardée, journal. Réglage `AiSettings.HdFinish` (`tout` / `arenes` / `jamais`).
- `AiSettings.Upgrade()` (appelé au chargement) : 1 792 x 768 ➜ 2 048 x 880 une seule fois (`SizeRevision` = 1).

## Choix du modèle d'images (0.2.9)

- Constat : `/v1/images/generations` d'Unsloth Studio ignore le champ `model` et dessine avec le modèle chargé (aucune erreur).
- `ImageModelPreset` (`Fast` = 4B Q4_K_M, `Pretty` = 9B Q5_K_M, base laissée à Unsloth) ; `AiClient.EnsureImageModelAsync` lit `/api/inference/images/status` et appelle `LoadImageModelAsync` si le dépôt ou le fichier diffère. Appelé au début de `AiMaps.DrawAsync`.
- `AiStatus.CheckLocalAsync` : pour un modèle hors préréglages non chargé, avertit au lieu de laisser dessiner avec un autre.
- Essai comparatif (arène porte-avions, 2048x880 + finition) : 4B 20 s + 73 s ; 9B 38 s + 158 s, nettement plus propre ; Z-Image Turbo écarté (personnages, vue plongeante, style plat).
- Niveau 16 000 px (7 images + 36 morceaux de finition) : 4B 141 s + 316 s ; 9B 342 s + 759 s.

## Liste et conseil des modèles d'images (0.2.10)

- `ImageModelPreset` : `Best` (FLUX.3 klein Q8_0, `Inpaint=false`), `Pretty` (9B), `Fast` (4B) ; `Recommend(vram)` : ≥ 11,5 Go ➜ Best, ≥ 7,5 ➜ Fast, sinon null, inconnu ➜ Fast ; `Fits(vram)`.
- `AiClient.HardwareAsync` (`/api/system/hardware`, `/api/system/disk`), `DownloadBytesAsync` (`/api/inference/images/download-plan`, `total_bytes` = reste à télécharger, 0 = déjà là), `LoadedCanInpaintAsync`.
- FLUX.3 klein : 2 048 px par côté au plus ; `mask_image` refusé (« inpaint is not supported ») ; image de départ sans masque : copie quasi identique, force ignorée. D'où : arènes avec FLUX.3 sans finition ; niveaux (`EnsureImageModelAsync(needInpaint: true)`) avec le 9B s'il est téléchargé, sinon le 4B.
- `SetupPage.ImageAiStep.ShowModels` : une seule liste à la fois (compteur `listRun`).
- Mesures : FLUX.3 2 048 x 880 en 57 s ; arène complète dans le studio en 165 s ; bascule FLUX.3 ➜ 9B ➜ FLUX.3 vérifiée.

## Niveaux par tronçons (0.3.0)

- `Story/SectionMap.cs` : `Plan` (un tronçon = `SectionWidth` ≈ 3 258 px à 1 400 de haut), `SectionPrompt` (lieu + `Focus` variable selon le tronçon et la graine + `NoLetters`), `Harmonize` (moyenne/écart par canal recalés sur la moyenne des tronçons, mur et sol séparés, 80 %), `Stitch` (bout à bout), `Joins`/`WindowX`/`SeamMask`/`SeamInit`/`PasteSeam`/`CrossFade`.
- Raccord : fenêtre de 1 024 x 880 centrée sur la jonction ; bande de ±176 px (+ fondu 64) remplacée dans l'esquisse par un dégradé horizontal entre ses bords puis floutée (sans cela l'IA recopiait la coupure), repeinte à force 1,0 avec masque, recollée avec fondu. Échec ➜ `CrossFade`.
- Raccord (0.3.2) : `SectionMap.SeamInit(window, center, shift)` remplit la bande avec le décor de chaque côté recopié par translation (`shift` largeurs de bande), en fondu enchaîné, mêlé au flou de l'original (le dégradé donnait un pan uni, le miroir des « V » au sol). Fondu de 112 px (`SeamFeather`). Après le dessin, `MatchBand` accorde moyenne et contraste de la bande, par tranches de 40 lignes, à ses voisins (120 px de chaque côté). `SeamVisibility` = écart de couleur entre les 32 colonnes de part et d'autre de la jonction, rapporté au fond ; au-dessus de `SeamRetryAbove`, `MapPainter.SeamsAsync` refait un tirage avec `shift = 0,6` et garde le meilleur (la graine ne change rien avec l'IA locale).
- `AiMaps.DrawAsync` (IA locale) : tronçons sans esquisse (`DrawFromAsync` avec `init` vide ➜ pas d'`init_image`), puis `SeamsAsync` avec `AiClient.SeamModelAsync` (modèle choisi s'il repeint, sinon 9B s'il est sur le PC, sinon 4B s'il est sur le PC, sinon aucun) et `EnsureLoadedAsync`. Finition HD seulement si les tronçons viennent d'un modèle qui repeint (4B / 9B).
- L'ancienne chaîne (`ChainedMap.FirstGuide`/`NextGuide`/`Mask`/`MatchColors`/`Stitch`) n'est plus appelée pour les cartes ; `ChainedMap.Resize`, `ToMap` et `FloorLine` restent utilisés.

## Qualité haute et temps estimé (0.3.1)

- `Ai/MapTime.cs` : `Seconds(preset, width, arena, high, wanted)` d'après les mesures sur RTX 3060 (arène FLUX.3 58 s, 9B 38 s, 4B 20 s ; image d'un niveau, raccords compris, 49 s avec le 9B, 25 s estimées avec le 4B (1.3.1) ; morceau HD 20 s (9 s pour le 4B) ; chargement 25 s aller et retour pour FLUX.3) ; `Text` (« environ 6 min », « environ 1 h 05 »). Null hors modèle local connu.
- `StoryGenerator.LevelWidth(stops)` / `StoryWidths(levels, volume)` : même calcul que la génération (4, 5 ou 6 étapes, jusqu'à 2 de plus vers la fin).
- `App/QualityBox.cs` : case + ligne de temps ; cochée = `AiSettings.HdAll`, décochée = `HdNever` (même réglage que Réglages ➜ 🤖). Utilisée dans `StoriesPage` (avec `count` et `vol`), `LevelsPage.Editeur` (`AiMapWidth`) et `SurvivalPage.Arenes` (arène seule, et une par lieu ouvert).
- `AiMaps.FinishAsync` : si le modèle chargé ne repeint pas une zone (FLUX.3), charge `SeamModelAsync()` et passe à `HdStrengthOverFlux` = 0,6 ; ajoute `HdDetail` à la consigne. La finition n'est plus sautée après des tronçons FLUX.3.

## Consigne d'image courte et sol aligné (0.3.2)

- Décor selon le lieu (1.3.3) : `SectionFrame.IsOutdoor` choisit la consigne `Outside` et `OutsideBorders` ; `PlaceFocus` remplace `SectionMap.Focus` hors des rues.
- Entrée de la porte défoncée (1.3.4) : `MapSupports.Doorway` prolonge le mur jusqu'au point d'ancrage (`foot`), 87 px sous le seuil, avec deux marches ; l'ouverture, calée sur la porte du jeu, ne bouge pas. `TweakEngineRevision` 39 réécrit les niveaux installés.
- Sol selon le lieu (1.3.2) : `SectionFrame.IsStreet` lit le début de la description ; hors des rues, croquis sans bordure et consigne `LayoutOneFloor`.
- IA locale (1.3.1) : `SectionsAsync` suit `FramedAsync`, comme Cloudflare, dès que `SeamModelAsync()` trouve le 9B ou le 4B ; tronçons `MapPainter.LocalFrame` (1 920 x 1 408), `SectionMap.MaxSections` = 24 en automatique. `SeamsAsync` ne sert plus que pour un modèle inconnu.
- `Story/MapPainter.cs` (cœur) : `SectionsAsync` (tronçons ➜ `AlignFloor` ➜ `Harmonize` ➜ `Stitch` ➜ `SeamsAsync` ➜ `ToMap` ➜ `FinishAsync` si qualité haute). `App/AiMaps.cs` n'est plus qu'un appel ; `HdStrength`, `HdStrengthOverFlux` et `HdDetail` y sont déplacés.
- `StoryGenerator.ImagePrompt` : « Lieu : … » puis « le lieu est désert » au début, puis `ViewPrompt` (vue de face, mur parallèle, sol au tiers bas aux joints parallèles au bas de l'image, sol jusqu'au pied du mur, sans voie, eau ni tranchée), le style (`StylePrompt`), `QualityPrompt`, `NoLetters` (tubes lumineux sans lettres, pas d'affiches), plus `ShopFronts` (stores en toile unis) si `IsShopStreet` — ajouté partout, il changeait une discothèque en rue de bars ; nommer un « bandeau » ou nier « aucun mot nulle part » fait au contraire revenir les lettres). Environ 1 600 caractères au lieu de 2 750 : la fin des longues consignes était ignorée.
- `StoryGenerator.SceneForImage` : remplace dans le lieu les mots qui font écrire FLUX (enseignes, néons, panneaux publicitaires, affiches, avis de recherche, « rue commerçante », boutiques ➜ vitrines, graffitis ➜ abstraits) et retire « traversé par des rails / un canal », « au bord d'un fleuve » ➜ « près du port » (voies et eau au fond formaient une tranchée de hauteur variable entre tronçons). La consigne de conception demande aussi à l'IA de texte de ne parler ni de personnes, ni d'enseignes, ni d'affiches.
- `SectionMap.AlignFloor` / `FloorEdge` / `StretchRows` : la limite mur / sol de chaque tronçon est la ligne horizontale au plus fort écart de luminosité à ±12 % de `FloorLine` ; chaque tronçon est étiré verticalement (haut et bas fixes) vers la médiane ; écart de plus de 6 % ➜ tronçon laissé tel quel (autre ligne trouvée). `Harmonize` utilise ensuite la limite médiane.
- `SectionMap.SeamPrompt` : « le décor continue sans interruption… sans pan de mur nu » au lieu de « un élément vertical (pilier…) au milieu », qui donnait de gros piliers et des pans de mur nus. Essayé aussi : bande à peine adoucie (±24 px) au lieu du dégradé flouté de `SeamInit` ➜ le modèle garde la coupure ; à écarter.
- `SectionMap.Focus` : « ouverture vers le fond » remplacée par « grand élément du lieu contre le mur, aucune ouverture vers le fond » (couloirs en perspective).

## Éditeur visuel et Cloudflare (0.3.3)

- `Pages/VisualLevelEditor.cs` : fenêtre qui travaille sur une copie du `NewMapSpec` ; `Commit` ne reporte que les étapes, les flammes et le sol. `Grab`, `DragTo` et `Drop` sont séparés des évènements souris pour être rejoués en mode capture (`niveaux@visuel-N`, compte rendu dans `visuel.txt`).
- `MapSpot` (dans `Levels/NewMap.cs`) : place relative à la zone de l'étape (X et profondeur de 0 à 1), bornée. `CrateSpots`, `GroundSpots` et `TrapSpots` sont nuls par défaut : place automatique, donc même fichier écrit qu'avant et `TweakEngineRevision` inchangée.
- `MapSupports.Effective` renvoie des copies des flammes : l'éditeur lit `NewMapSpec.Lights` pour celles posées à la main.
- Cloudflare (`AiClient.CloudflareDrawAsync`) : `POST accounts/{id}/ai/run/@cf/black-forest-labs/flux-2-klein-4b` en multipart (`prompt`, `width`, `height`, `seed`, `input_image_0`). Tronçons de 1 920 x 832, ou 1 920 x 1 408 en qualité haute (sans finition par morceaux).
- Pas de zone masquée chez Cloudflare, et référence de 504 px au plus : les raccords passent par `Story/SectionFrame.cs` (1.0.1).
  1. `DraftsAsync` : un brouillon d'un mégapixel par tronçon, d'après un croquis mur / sol (`Sketch`). `WallFoot` trouve le pied du mur, `StretchRows` l'amène à `ChainedMap.FloorLine`.
  2. `CommonFloor` : un seul sol pour toute la carte, répété avec une période différente de celle des tronçons.
  3. `Bridge` : pilier sur chaque rencontre ; pour une carte existante, les lignes du sol glissent d'un côté à l'autre (`SeamSketch`, `soft`).
  4. `RefitAsync` : repeint des fenêtres qui se chevauchent de 340 px, chacune centrée sur un tronçon. `Sew` recale teinte, lumière et hauteur (`RowShift`), puis coupe au plus discret.
- `RefitAsync` sert aussi à « Refaire tous les raccords », avec Cloudflare ou l'IA locale (`AiClient.RedrawAsync`, un mégapixel au plus en local).
- Écartés après essai : centre effacé (pans gris), bords en miroir (taches symétriques), pan de mur commun (coupures à ses bords).

## Éléments du jeu posés à la main (0.3.5)
- `MapProps` : liste fermée de `BallData` (champ 17 du nœud) et `HazardData` (champ 16) qui portent leur propre dessin. `MapStop.Props` garde le type et un `MapSpot` ; liste vide par défaut, donc même fichier écrit qu'avant.
- Taille réelle (1.1.0) : `AnimatedSprites` recompose les images animées du jeu (100 pixels par unité, y vers le haut) ; `ObjectLooks` en tire l'image au repos et le point d'appui d'un élément. Une boule (`BallData`) pend à un crochet dont la hauteur est au champ 2 (virgule fixe, 16 bits). `VisualLevelEditor.Taille.cs` lit les images en arrière-plan et ferme les fichiers du jeu avant de rendre la main.
- Rocher : le piège est invisible (`2=0`, `3=-1`) jusqu'à ce que la liane, un `DestroyableObjectData` à part (champ 11), lui envoie « Hit » par l'action 58 avec son numéro de nœud (à partir de 900). Posé seul, il n'apparaît jamais.
- Écartés : arc électrique (sort de nulle part sans son câble), et tout piège relié à une dalle ou à un décor de sa carte d'origine.
- Survie : `PropKind.Arena` limite aux éléments venus d'une arène du jeu ; `StopFlames` est vide dans une arène.

## Répartition des demandes d'IA (0.3.4)

- `AiJob` (`Long`, `Short`) et `AiSettings.For(job)` : copie des réglages où Cloudflare remplace `ImageProvider` ou `TextProvider` selon `CloudflareImages` et `CloudflareTexts` (« jamais », « longues », « courtes », « toutes »). Les fournisseurs enregistrés restent l'IA habituelle.
- Dans le studio, un traitement passe toujours par `AiKeyStore.Client(job)` ; `Client()` ne sert qu'aux essais de connexion et au modèle local. Une arène ou une retouche est courte ; une série d'arènes, une carte de niveau ou une histoire est longue ; l'analyse est courte pour une seule carte.
- Texte et images à regarder : `accounts/{id}/ai/v1/chat/completions` (compatible OpenAI), modèle `@cf/google/gemma-4-26b-a4b-it`, `max_completion_tokens` fixé, sans `response_format`.
- `CloudflareBox` : encadré commun aux Réglages et à la Configuration initiale. `Upgrade` reprend le choix de la 0.3.3.

## Retouche de l'image (0.3.4)

- `Story/MapRetouch.cs` (cœur) : type de demande (`Guess`), numéro de raccord, zone, fenêtre, esquisse, masque, recollage. `MapPainter.RetouchAsync` renvoie une `RetouchProposal` sans toucher à la carte ; `Pages/VisualLevelEditor.Retouche.cs` demande l'accord, puis applique.
- Effacer : le défaut n'est jamais nommé dans la demande à l'IA, et la zone est d'abord remplie avec le décor voisin. FLUX dessine ce qu'on cite et recopie ce qu'il voit.
- Ajouter ou changer : ni le lieu ni la phrase de style ne sont envoyés, car ils ajoutaient des halos et une lueur orange.
- Raccord seul (1.0.1) : `MapPainter.RepairSeamAsync`, le même pour Cloudflare et l'IA locale. `SectionFrame.Bridge` pose un pilier (`OldPillarHalf`, assez large pour couvrir l'ancienne bande) et fait glisser les lignes du sol (`SeamSketch`, `MatchRows`) ; l'IA redessine la fenêtre, puis `ApplyRepair` la recale et ne recolle que la zone du raccord.
- Relancer : l'IA locale rend la même image pour la même esquisse, donc la fenêtre ou la largeur de bande change à chaque essai.
- `NewMapSpec.SectionPx` garde la largeur des tronçons pour retrouver les raccords (0 = carte d'avant la 0.3.4, -1 = inconnue).
- 0.3.4 : `MapPlaces` relie un lieu (`NewMapSpec.Place`, sinon mots de la description) à ses dessins embarqués (`Levels/Decors/*.png`) et à ses `DestroyableObjectData`. `MapSupports.Paint` peint les lance-flammes dans la carte : bouche (`Mouths`) à `JetAbove` = 52 px au-dessus du point du danger ; la buse du jeu n'est plus posée. `CrateFor` choisit l'objet, sauf `MapStop.CrateChosen`. `TweakEngineRevision` 37.
- Mode capture : dessin forcé sans écran (`App.DrawWithoutDisplay`), sinon les images sont vides quand la session Windows est en arrière-plan.

## Éditeur de carte (1.6.0)
- `Pages/MapEditorPage.cs` : vignettes, ouverture de `VisualLevelEditor` sur une copie, contrôle, `LevelLibrary.Save`, puis mise à jour de l'histoire ou de la survie jouée. `MainWindow.ReleaseMap` refuse une carte modifiée ailleurs.
- `Levels/MapItems.cs` : ajout, changement, déplacement et retrait d'un seul objet. `Pinned` fige la place, le type et le contenu actuels des autres avant d'écrire, car le tirage dépend du nombre d'objets. Un déplacement seul ne fige que les places.
- `MapSpot.Kind` et `MapSpot.Item` : nuls = tirage de l'étape, `Item` vide = rien. Nuls par défaut, donc même fichier écrit qu'avant et `TweakEngineRevision` inchangée.
- `NewMapSpec.StopsPlaced` : zones posées à la main. `Arrange` les garde si elles tiennent, sinon appelle `Spread` ; `Densify` n'ajoute alors pas d'étape de relais.
- `Pages/VisualLevelEditor.Objets.cs` : liste « Ajouter », élément choisi, panneau de réglages.
- `Pages/VisualLevelEditor.Ennemis.cs` (1.7.0) : ennemis d'une zone et copie d'un élément. Captures : `niveaux@ennemis-N`, `personnages@partage-survie`, `personnages@couleurs-TENUE`.
- Partage d'une survie (1.7.0) : `ShareFile.ExportSurvival`, format 2 ; les fichiers sans survie restent au format 1.

## Import d'arènes (1.5.0)
- `Levels/ArenaImport.cs`, sans écriture : `Sources` (fichiers et dossiers ; l'image d'une carte choisie avec son `niveau.json` n'est pas reprise), `BiomeFromName` (mots entiers, sans accents), `EmptiestBiome` (lieu rétro en dernier), `Fit` (partagé avec l'éditeur), `Read`, `Survival` (limite `MaxArenasPerBiome`, `ArenasOnly` si un lieu déborde).
- Une carte lue est contrôlée par `ShareFile.Check`, comme un partage, et reçoit un nouvel identifiant.
- `Pages/SurvivalPage.Import.cs` : bouton, dépôt (`MainWindow.OnDrop`, page Survie seulement), enregistrement arène par arène. Capture : `survie@importe-DOSSIER`.

## « Reprendre ? » en Survie (1.4.0)
- `SurvivalResumeEngine` (Core) : avec `Ask`, aucune vie n'est donnée d'avance. À la mort d'un joueur sans vie, il attend `AskDelayFrames` (45 images ; la fin de partie arrive vers 215), fige le jeu, pose la question, puis écrit 1 vie dans toutes les copies de la partie si la réponse est oui. Le jeu dépense lui-même cette vie pour faire revenir le personnage.
- `WindowsGameFreezer` : `NtCreateProcessStateChange` (Windows 11), dont l'objet relance le jeu si le logiciel s'arrête brusquement ; sinon `NtSuspendProcess`, relancé à la fermeture normale. Si le gel ou la fenêtre échoue, le retour est automatique.
- `ResumePrompt` (App) : fenêtre transparente sur son propre fil, qui ne prend jamais le premier plan. Clavier par crochet `WH_KEYBOARD_LL` (appuis retenus, relâchements transmis), manette par XInput. Appuis ignorés pendant 700 ms.
- La recherche en mémoire dure plus d'une seconde : elle est évitée tant que la copie suivie avance ou qu'un joueur est à terre, sinon la question arriverait après la fin de partie.
- Piège d'essai : une fenêtre qui appelle `SetForegroundWindow` ou attend le jeu reste bloquée tant qu'il est figé.
