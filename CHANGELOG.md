# Journal des modifications

Toutes les évolutions notables de SOR4 Mod Studio sont notées ici, à chaque commit qui change une fonction.
Format : [Keep a Changelog](https://keepachangelog.com/fr/1.1.0/). Numérotation : [versionnage sémantique](https://semver.org/lang/fr/).

## [Non publié]

## [1.7.0] - 2027-01-01

### Ajouté
- 👊 **Ennemis réglables dans l'éditeur de carte** : cliquez sur une zone de combat pour choisir ses ennemis, leur nombre, leur côté et leur rythme d'arrivée.
- 📋 **Copier un élément dans une autre zone**, ou dans toutes les autres, avec son type et son contenu.
- 📤 **Partager une survie complète** : ses réglages et ses arènes partent dans un seul fichier. La 1.7.0 est nécessaire pour l'ouvrir ; les autres partages restent lisibles par les versions précédentes.

### Modifié
- 🎨 **Couleurs des tenues 2 à 4** : elles reprennent les parties de la tenue d'origine. La ceinture de Floyd, les bandages noirs de Cherry, le gilet et le pantalon d'Axel et le bandeau de Shiva (SOR2) se recolorent.
- 🗑️ Éditeur : « Sac poubelle » s'appelle maintenant « Poubelle en métal », et « Poubelle » « Poubelle de rue », comme leur dessin.

### Corrigé
- 🎨 « Modifier les couleurs » est proposé aussi pour les personnages en plus créés sans photo, avec les couleurs déjà choisies. Ceux créés avant la 1.7.0 repartent des couleurs de leur tenue.
- Un personnage créé n'apparaît plus comme une tenue du jeu dans la liste, ce qui pouvait fausser le choix de la tenue.
- 🕶️ Les verres de lunettes ne prennent plus la couleur des cheveux sur un crâne rasé.
- 🙂 La tête est mieux dessinée sur les 23 images où le personnage se penche. Le logiciel propose de mettre à jour les personnages déjà créés.
- 💙 Corps de Blaze : cheveux et veste ne se mélangent plus sur les images à l'éclairage bleu.
- ⭐ L'aperçu « Attaque étoile » ne paraît plus vide.

## [1.6.0] - 2027-01-01

### Ajouté
- 🗺️ **Page « Éditeur de carte »** : tous vos niveaux et toutes vos arènes en vignettes. Une carte s'ouvre directement sur son image, s'enregistre, puis s'essaie dans le jeu.
- ➕ **Ajout à l'endroit voulu** : objets à casser, objets à ramasser, pièges et événements rejoignent les éléments du jeu et les flammes dans la liste « Ajouter ».
- 🎛️ **Réglages élément par élément** : type d'un objet, contenu d'une caisse, événement, position exacte en pixels. Changer ou retirer un objet ne modifie pas les autres.
- 🗑️ Clic droit, touche Suppr ou bouton « Retirer » pour tous les éléments ; Ctrl+Z annule.
- 🚫 Un ajout impossible est refusé avec la raison (hors d'une zone de combat, trop d'objets, élément que la Survie n'affiche pas).

### Modifié
- ⚔️ Les zones de combat déplacées à la main gardent leur place à l'enregistrement. Si elles ne tiennent plus dans la carte, elles sont réparties régulièrement comme avant.
- « Copier cette étape » copie aussi la place et les réglages de ses objets.

## [1.5.0] - 2027-01-01

### Ajouté
- 📥 **Importer des arènes de Survie, une ou plusieurs à la fois** (page Survie, carte Mes arènes) : des images, ou des cartes avec leurs réglages (`niveau.json` et son image). Le lieu se choisit, ou se déduit du nom du fichier ; sinon les arènes sont réparties dans les lieux les moins remplis.
- 🗺️ **Un niveau peut devenir une arène** : le milieu de son décor et son sol sont gardés, sans ses étapes ni ses ennemis.
- 🔥 À la fin de l'import, le logiciel propose une survie qui joue les arènes importées.
- 🖱️ Page Survie ouverte, des images ou un dossier peuvent aussi être déposés sur la fenêtre.

## [1.4.0] - 2027-01-01

### Ajouté
- ❓ **« Reprendre ? » dans le jeu, en Survie et en Combat de boss** : à chaque mort, le jeu se met en pause et pose la question par-dessus l'image, avec le nombre de reprises restantes. Oui : le personnage revient sur place avec ses étoiles. Non : la partie se termine normalement. Réponse au clavier, à la manette ou à la souris.
- 🎛️ Réglages ➜ Survie : une case permet de garder l'ancien retour automatique. Si la reprise en Survie était déjà activée, la question l'est aussi.

### Modifié
- Avec la question, les reprises ne sont plus données d'avance : elles sont comptées une par une, à chaque « Oui ».

## [1.3.4] - 2026-12-31

### Corrigé
- 🚪 **Entrée de la porte défoncée** : le mur peint autour de la porte s'arrêtait au-dessus du sol et semblait flotter. Il descend maintenant jusqu'au sol, avec deux marches sous la porte. Les niveaux déjà installés sont mis à jour au démarrage du logiciel, jeu fermé.

## [1.3.3] - 2026-12-31

### Corrigé
- 🏙️ **Décor des cartes peintes par l'IA** (locale et Cloudflare) : la 1.3.2 ajoutait des bibliothèques et des bureaux là où ils n'ont rien à faire (quai de métro, toits). Les lieux à ciel ouvert ont maintenant un vrai décor extérieur, et les lieux fermés seulement les équipements qui leur sont propres.

## [1.3.2] - 2026-12-31

### Corrigé
- 🕺 **Sol des cartes peintes par l'IA** (locale et Cloudflare) : seules les rues ont un trottoir et une chaussée. Une discothèque, un entrepôt ou une station de métro ont maintenant un seul sol, et un mur plus meublé.

## [1.3.1] - 2026-12-31

### Corrigé
- 🧵 **Cartes de niveaux peintes par l'IA locale** : elles suivent maintenant la même méthode que Cloudflare (sol commun, un pilier à chaque rencontre de deux images). L'ancienne repeignait une bande étroite à chaque raccord et pouvait dédoubler des objets. Il faut le 9B ou le 4B dans Unsloth Studio ; sinon l'ancienne méthode reste utilisée.
- 🗺️ **Longues cartes** : en mode automatique, au-delà d'environ 23 000 px, la fin de la carte pouvait répéter son début. Le nombre d'images suit maintenant la longueur.
- ⏱️ Temps estimé des niveaux recalé sur cette méthode : environ 10 minutes pour 21 300 px avec le 9B sur une RTX 3060.

## [1.3.0] - 2026-12-31

### Ajouté
- 📤 **Partage** : un personnage créé d'après une photo, un niveau, une arène de Survie ou une histoire (avec ses niveaux) tient dans un seul fichier `.sor4partage`. Sur l'autre PC : « 📥 Ouvrir un partage », ou déposer le fichier sur la fenêtre. Rien d'existant n'est remplacé : un nom déjà pris reçoit un numéro.
- 🗺️ **Import d'une arène complète** : image, lieu et réglages arrivent ensemble par le partage.
- La photo n'est jamais dans le fichier. Le visage dessiné, lui, reste reconnaissable : le logiciel le rappelle avant de partager.
- Aucune image du jeu n'est partagée : un personnage est repeint sur le PC qui le reçoit, et une carte faite avec « 🧱 Assembler des décors du jeu » est refusée.

## [1.2.0] - 2026-12-31

### Ajouté
- 🔎 **Contrôle automatique des personnages** : avant l'enregistrement d'un personnage créé depuis une photo, le logiciel cherche les trous dans les vêtements, les morceaux détachés du corps (tête, main) et, sur le corps d'Axel, les taches couleur peau. Les images douteuses sont montrées, défaut entouré, et vous choisissez d'enregistrer ou non. Le contrôle se fait aussi pendant la mise à jour en un clic.

### Corrigé
- 💪 **Corps d'Axel** : des avant-bras et des mains levés près de la tête étaient coupés du corps, des bouts de ruban restaient en l'air, des trous subsistaient dans la veste et des éclats couleur peau sur les chaussures.
- 🧑 **Corps de Cherry** : tête décalée sur une image.
- Les personnages déjà créés se corrigent avec « 🔄 Mettre à jour mes personnages », sans reprendre la photo.

## [1.1.0] - 2026-12-31

### Ajouté
- 📏 **Éditeur visuel à taille réelle** : objets cassables, objets au sol, pièges, flammes, boules, liane, grille et porte apparaissent avec leur dessin et leur taille dans le jeu, posés à leur vraie place. L'élément à ajouter se montre en transparence sous la souris avant le clic. La case « 📏 Taille réelle » permet de revenir aux icônes.
- 🔄 **Mise à jour des personnages en un clic** : quand le logiciel sait mieux dessiner les personnages, la page Personnages propose de refaire ceux déjà créés. Têtes, couleurs, réglages et place dans le jeu sont gardés, sans reprendre la photo.
- 🎬 **Aperçu animé** : « Voir en mouvement » montre le personnage au repos, en marche, en saut, pendant ses coups, touché et au sol, avec pause, image par image et ralenti. Disponible aussi avant d'enregistrer un nouveau personnage.

### Corrigé
- 🧑 **Tête absente ou trouée sur le corps d'Axel** : la tête manquait sur une image de l'enchaînement de coups, et le bandeau effacé laissait des trous sur cinq autres images.
- ☑️ La coche des cases était presque invisible (clair sur blanc).
- 🔒 Si un autre programme utilise les images du jeu, le logiciel le dit avant d'écrire et ne change rien. Avant, le personnage pouvait être retiré du jeu.

## [1.0.4] - 2026-12-31

### Corrigé
- 👕 **Taches couleur peau sur les vêtements avec le corps d'Axel** : sur certaines images, des plis du tee-shirt, des carreaux de la chemise nouée à la taille et des parties des chaussures prenaient la couleur de la peau ou des gants, et clignotaient pendant les mouvements. Ils suivent maintenant la couleur choisie pour « Tee-shirt et chaussures ».
- Un personnage déjà créé se met à jour sans reprendre la photo : « 🎨 Modifier les couleurs », puis « 💾 Enregistrer ces couleurs ».

## [1.0.3] - 2026-12-30

### Corrigé
- 🧍 **Cou trop fin et tête mal placée sur le corps d'Axel** : le personnage a maintenant un cou large, de la nuque au col, à la carrure d'Axel. La tête, un peu plus grande et plus en arrière, a le menton à la hauteur de celui d'Axel et la même inclinaison, front en avant ; un trait net sépare la mâchoire du cou. Elle remplit l'espace entre les deux côtés du col comme celle d'Axel, et la peau du cou touche le col, avec le relief du dessin d'origine. Le haut du crâne n'est plus coupé sur les images de garde, et la veste ne remonte plus le long du visage.
- Un personnage déjà créé se met à jour sans reprendre la photo : « 🎨 Modifier les couleurs », puis « 💾 Enregistrer ces couleurs ».

### À savoir
- Les poses où le corps est plié en avant gardent le raccord de la 1.0.2.

## [1.0.2] - 2026-12-28

### Corrigé
- 🧍 **Cou des personnages créés sur le corps d'Axel** : la tête semblait posée à côté du corps, avec des vides et des morceaux de col déchirés. Le cou descend maintenant jusqu'au torse, passe sous le col, et la veste se referme derrière la nuque. Les restes du bandeau dans le dos et les taches couleur peau sur le tee-shirt sont nettement réduits.
- Un personnage déjà créé se met à jour sans reprendre la photo : « 🎨 Modifier les couleurs », puis « 💾 Enregistrer ces couleurs ».

## [1.0.1] - 2026-12-28

### Ajouté
- 🧵 **Refaire tous les raccords** (éditeur visuel ➜ 🪄 Retoucher l'image) : répare en une fois une carte déjà peinte. Vous choisissez Cloudflare ou l'IA de votre PC, l'avant et l'après s'affichent, et rien ne change sans votre accord.

### Corrigé
- 🆓 **Cartes peintes avec Cloudflare** : les images étaient peintes sans voir leur voisine, d'où des voitures coupées et un trottoir qui changeait de hauteur. Elles partagent maintenant la même mise en page et le même sol ; un pilier couvre chaque rencontre et les images sont cousues là où cela se voit le moins.
- **« Refaire un raccord »**, avec Cloudflare ou l'IA de votre PC : la bande était trop étroite et pouvait couper une voiture ; avec Cloudflare, elle ne tombait pas en face du décor. La zone est plus large, sol compris, recalée, et un pilier couvre la rencontre des deux images. « Relancer » change de pilier.
- Avec Cloudflare, le pied des murs arrive à la hauteur où marchent les personnages.
- L'estimation des neurones suit la nouvelle méthode.

## [1.0.0] - 2026-12-28

### Ajouté
- 📥 **Installeur** : `SOR4ModStudio-Installation.exe` pose le logiciel dans votre compte Windows, avec une entrée dans le menu Démarrer et, au choix, une icône sur le Bureau. Aucun droit d'administrateur n'est demandé, et la désinstallation garde vos mods, sauvegardes et personnages.
- Le fichier seul `SOR4ModStudio.exe` reste proposé, sans installation. Les mises à jour depuis le logiciel marchent dans les deux cas.
- 📖 **Manuel illustré à jour** : nouvelles captures de toutes les pages, la création d'un personnage d'après une photo en images, et un guide « Je veux… » pour trouver la bonne section.

### Corrigé
- Les pages Personnages, Histoires, Niveaux et Réglages pouvaient afficher leurs cartes en double quand on y arrivait par un bouton d'une autre page, ou en y revenant pendant leur chargement.

### À savoir
- Windows peut afficher un avertissement à la première ouverture : le logiciel n'est pas signé.
- Cloudflare n'a pas encore été essayé avec un vrai compte.

## [0.3.12] - 2026-12-28

### Corrigé
- 🗡️ **Armes bien tenues par Shiva (SOR4) et Roo (SOR3)** : l'arme est dans la main de Shiva et dans le gant de Roo, au lieu de flotter à côté, debout, en marche, en saut, en frappe et au lancer. La correction vaut pour toutes les armes et pour les personnages créés à partir d'eux.
- Le jeu déjà modifié est mis à jour tout seul à l'ouverture du logiciel.

### À savoir
- Vu en jeu à l'Entraînement avec la hallebarde et le tuyau en plomb, plus le sabre laser pour Shiva. Un personnage créé à partir de Shiva a été vu avec la hallebarde. Les autres armes suivent le même point de prise, sans avoir été essayées une à une.
- Pour lancer une arme : une direction + la touche de ramassage. Sans direction, le personnage la pose : c'est le fonctionnement normal du jeu.

## [0.3.11] - 2026-12-28

### Ajouté
- 📷 **Quatre corps de plus pour créer un personnage d'après une photo** (page Personnages, étape ⑤) : **Adam, Floyd et Shiva** pour un homme, **Cherry** pour une femme, dans leur tenue de SOR4. Ils s'ajoutent à Axel et Blaze.
- Les bras mécaniques de Floyd restent en métal, et la guitare de Cherry garde sa couleur.
- ✊ **Personnage créé à partir de Shiva** : une case choisit s'il lance l'arme dès qu'il la ramasse, comme Shiva, ou s'il la garde en main pour frapper. Elle se change à la création et après. Le Shiva du jeu ne change pas.
- Pour ces quatre corps aussi, les couleurs (peau comprise) et la case « Peut ramasser les armes » se changent après la création.

### Corrigé
- Changer les couleurs d'un personnage créé le déplaçait en fin de liste, à l'écran de sélection aussi : une partie commencée pouvait reprendre avec un autre personnage. Il garde maintenant sa place.

### À savoir
- L'arme gardée en main par un personnage créé à partir de Shiva n'est pas encore bien calée dans sa main.
- Sur les quelques poses où la tête de Shiva est cachée, sa longue chevelure reste, à la couleur de la photo.

## [0.3.10] - 2026-12-27

### Ajouté
- 📷 **Créer un personnage d'après une photo** (page Personnages, étape ⑤) : le visage, les cheveux, la barbe et les couleurs viennent de la photo, redessinés dans le style du jeu. Il s'ajoute à la sélection du personnage, sans remplacer personne.
- Deux corps au choix : **homme, avec le corps d'Axel**, ou **femme, avec le corps de Blaze** (SOR4). La carrure, la forme des vêtements, les coups et les animations sont les leurs. Les longs cheveux de Blaze restent, à la couleur de la photo.
- 🗡️ Pour chaque personnage créé, la case « Peut ramasser les armes » s'active ou se désactive à la création et après.
- La peau et les cheveux du corps prennent la couleur du visage dessiné. Les couleurs, peau comprise, se changent avant ou après la création (« 🎨 Modifier les couleurs »), et le visage suit. Elles se corrigent à la palette ou à la pipette sur la photo, chaque tête peut être redessinée seule, et cinq poses montrent le résultat avant la création.
- Les têtes sont dessinées par l'IA locale ou par Cloudflare. Avec Cloudflare, le visage n'est envoyé qu'après votre accord.

## [0.3.9] - 2026-12-27

### Modifié
- 🎨 **Recoloriage des personnages plus complet** (page Personnages) : les vêtements noirs ou presque noirs, comme les pantalons des tenues sombres, prennent maintenant vraiment la couleur choisie, avec leurs plis.
- Un clic sur un vêtement noir, gris ou blanc dans l'image « Avant » choisit la bonne partie, comme son raccourci.
- Depuis une partie noire ou blanche, les couleurs proposées sont assez vives pour se voir.

### Corrigé
- **Tenues à palette des personnages rétro** (SOR1 à SOR3) : elles se recolorent partie par partie, et l'aperçu montre les vraies couleurs de la tenue.
- **Personnages de SOR2 et SOR3** : les ombres foncées suivent le vêtement au lieu de garder leur couleur d'origine (Shiva, Zan, Max, Roo, Axel, Blaze, Skate).
- **Adam SOR1, tenues 2 à 4** : le débardeur ne pouvait pas être recoloré.

## [0.3.8] - 2026-12-27

### Ajouté
- 🔗 **Télécharger directement depuis Nexus Mods** (page Mods) : un clic sur « Mod Manager Download » sur la page d'un mod l'amène dans votre bibliothèque. Un compte gratuit suffit ; il faut coller une fois sa clé personnelle et autoriser le logiciel à ouvrir ces liens.
- Rien n'est téléchargé sans votre accord. Les liens des autres jeux sont transmis au logiciel qui s'en occupait avant (Vortex par exemple), et l'association se retire du même endroit.
- La clé personnelle est chiffrée pour votre compte Windows, comme celles des IA.

## [0.3.7] - 2026-12-27

### Ajouté
- 🌟 **Créer un personnage en plus** (page Personnages, étape ④) : il s'ajoute à droite de Shiva à la sélection du personnage, sans remplacer personne. Il reprend les coups et les animations d'un des 21 personnages du jeu, avec son propre nom, sa vie, sa force, ses couleurs, son portrait et son visage dans la barre de vie. Quatre au plus dans le jeu.
- Chaque personnage créé peut être retiré du jeu, remis ou supprimé depuis la même page. Une partie commencée avec un personnage retiré se reprend avec un autre.

### Corrigé
- Une image vide inscrite dans la liste des dépendances du jeu le faisait planter au démarrage : le logiciel n'en inscrit plus.

## [0.3.6] - 2026-12-27

### Ajouté
- 🧩 **Combiner plusieurs mods qui changent les données du jeu** (par exemple un rééquilibrage et des boss jouables). À l'activation du second, le logiciel propose de combiner ou de remplacer. Chaque mod est comparé au jeu d'origine, et seuls ses vrais changements sont repris.
- ⚖️ **Désaccords annoncés** : si deux mods changent la même valeur, le dernier activé l'emporte, et un bilan nomme les éléments concernés. « ⭐ Rendre prioritaire » inverse le choix, « 🧩 Voir la combinaison » réaffiche le bilan.
- 🛑 Un mod prévu pour une autre version du jeu n'est pas combiné ; la raison est affichée avant toute modification.

### Corrigé
- Si le jeu était déjà modifié avant l'installation du logiciel, une copie d'origine authentique laissée dans `data` par un autre outil sert de point de comparaison. Elle est seulement lue.

## [0.3.5] - 2026-12-27

### Ajouté
- 🪨 **Éléments du jeu dans l'éditeur visuel** (liste « Ajouter ») : boule de démolition, boule à étoiles, boule de pierre, et liane à frapper qui fait tomber un rocher. On choisit, on clique dans une zone de combat ; glisser pour déplacer, clic droit pour retirer. Six au plus par zone. Comme dans le jeu, ils touchent aussi bien les ennemis que le joueur.
- 🏟️ **Éditeur visuel pour les arènes de Survie** (bouton sous l'aperçu de l'arène) : objets au sol, pièges, flammes et éléments du jeu se placent à la souris, et l'image peut y être retouchée. Seuls les éléments qui viennent d'une arène du jeu y sont proposés.

### Corrigé
- Un lance-flammes d'étape inscrit dans le fichier d'une arène était peint sans jamais tirer : il ne l'est plus.

## [0.3.4] - 2026-12-27

### Ajouté
- 🪄 **Retoucher l'image par une phrase** (éditeur visuel ➜ « Retoucher l'image ») : on encadre un endroit, on écrit ce qui ne va pas ou ce qu'il faut ajouter (« un personnage est présent », « le raccord entre l'image 2 et l'image 3 est trop voyant », « ajoute un distributeur contre le mur »), et l'IA repeint cette zone seulement.
- ✅ **Rien ne change sans accord** : une fenêtre montre l'avant et l'après, avec Accepter, Relancer (demande modifiable) et Refuser. Ctrl+Z annule aussi une retouche acceptée.
- 🧵 Les raccords des cartes peintes par l'IA sont numérotés dans l'éditeur ; un clic, ou leur numéro dans la phrase, suffit à les choisir.
- 🚪 **Événements déplaçables** dans l'éditeur visuel : grille et porte le long du mur, lance-flammes en profondeur.
- 🆓 **Cloudflare au choix, pour les images et pour les textes** : on lui confie les demandes **longues** (carte de niveau, histoire, une arène par lieu, analyse de plusieurs cartes), les **courtes** (une arène, une retouche, l'analyse d'une carte), **toutes**, ou **aucune**. Le reste va à l'IA habituelle, par exemple le modèle local. Images et textes se règlent séparément.
- 🧩 **Éléments de décor selon le lieu** : 13 lieux (rue, toits, chantier, usine, laboratoire, métro, port, luxe, club, temple, château, base militaire, bureaux), reconnus dans la description de la carte ou choisis à la main (« Lieu »), pour les niveaux et les arènes de Survie.
  - **Lance-flammes** : 9 modèles peints, posés au sol, dont le feu sort exactement de la bouche (tuyau de fonte dans la rue, lion en bronze dans un penthouse, machine de scène au club, dragon de pierre au temple…).
  - **Murs de la grille et de la porte** : brique, béton, tôle, carrelage, boiserie, pierre, panneaux de laboratoire ou de club.
  - **Torches et braseros** : fer, bronze ou pierre.
- 📦 **Objets cassables selon le lieu**, avec 11 objets du jeu en plus : caisse de navire, tonneaux rouge et toxique, fontaine à eau, tabourets et table de bar, fauteuil, chaises pliantes, armure. Un objet choisi à la main est gardé tel quel.
- 🧠 Cloudflare peut maintenant imaginer les niveaux et regarder les images (modèle Gemma 4 26B), en plus de les peindre.

### Modifié
- Cloudflare a son propre encadré, le même dans Réglages ➜ 🤖 et dans 🚀 Configuration initiale (étape 5). Il dit en clair quelle IA fera quoi, et refuse un réglage incomplet. Un choix fait en 0.3.3 est repris (« toutes » les images).
- L'assistant et la page Histoires nomment l'IA qui fera le travail. L'estimation de durée ou de neurones suit l'IA réellement utilisée.
- Part gratuite épuisée : la demande s'arrête avec un message. Le logiciel ne passe jamais à une autre IA sans le dire.

### Corrigé
- 🔥 **Lance-flammes incohérent avec la carte** : la buse du jeu, faite pour descendre dans une fosse, semblait plantée à côté de son feu, dans la même matière partout.
- 🗑️ **Objets hors sujet** (sacs poubelle dans un penthouse, vases sur les toits, tonneaux sur une piste de danse) : ils venaient d'un tirage au hasard parmi tous les objets. Les niveaux déjà installés sont mis à jour tout seuls ; un objet choisi à la main avant la 0.3.4 est à choisir de nouveau.
- Les objets cassables ne se posent plus devant les lance-flammes.
- 🚪 **Prisonnier resté enfermé derrière la grille**, ce qui bloquait l'étape : le logiciel reprenait un prisonnier du niveau 2-1 dont la sortie ne convient qu'à sa cellule d'origine. Il en prend un qui sort tout droit, et tous sortent avant que la grille ne se referme. Les niveaux déjà installés sont mis à jour tout seuls.

### Vérifié
- Grille, porte et lance-flammes déplacés : **vus en jeu** à leur nouvelle place (copie d'essai, Ruelle Sombre 2). Prisonnier sorti, étapes de la grille et de la porte terminées.
- Décors et objets selon le lieu : **vus en jeu** dans la rue, le métro, les docks, le club, le laboratoire, la tour, le penthouse et un château (lance-flammes, objets, contenu libéré). Murs, torches et braseros contrôlés sur l'image de 8 vraies cartes, pas en jeu. Arènes de Survie : couvertes par les tests seulement.
- Choix de l'IA selon la longueur, demandes de texte et d'image à regarder, part épuisée : couverts par les tests ; écrans contrôlés par captures.
- Retouche essayée avec l'IA locale (FLUX.2 9B) sur une copie de deux vrais niveaux : ajout, effacement, trois raccords ; refus, relance, acceptation et annulation rejoués dans le logiciel.
- Raccord entre deux images très différentes : plus de coupure, mais un léger dédoublement ou un journal étiré peut rester. « Relancer » propose une autre version.
- **Pas encore vérifié** : Cloudflare avec un vrai compte (cartes, textes, retouche, consommation).

## [0.3.3] - 2026-12-27

### Ajouté
- 🖱️ **Éditeur visuel des niveaux** (Niveaux ➜ la carte ➜ « Éditeur visuel ») : la carte en grand, avec tout ce que le jeu y placera. On fait glisser les zones de combat, le haut et le bas du sol, les objets cassables, les objets au sol, les pièges et les flammes. Double-clic pour ajouter une étape, clic droit pour retirer une flamme, Ctrl+Z pour annuler. Deux zones de combat ne peuvent pas se chevaucher, et les objets restent dans leur zone et sur le sol.
- 🆓 **Cloudflare Workers AI pour peindre les cartes**, sans IA locale ni carte bancaire : compte gratuit, 10 000 neurones par jour. Le logiciel affiche une estimation de la consommation avant de dessiner, et un message clair quand la part du jour est épuisée. Le jeton est chiffré sur le PC, comme les autres clés.

### Vérifié
- Éditeur visuel : glisser-déposer rejoué par le logiciel sur le PC, avec une copie d'un vrai niveau (étape, objet, sol, flamme, ajout, refus, annulation, validation).
- Places choisies **vues en jeu** (copie d'essai, Ruelle Sombre 2) : quatre poubelles en losange, deux objets au sol et un jet de vapeur apparaissent là où ils ont été placés, pas aux places automatiques.
- Cloudflare : demande, réponse et erreurs couvertes par les tests ; l'adresse répond et refuse un faux jeton. **Aucune carte n'a encore été peinte avec un vrai compte** : la qualité, les raccords et la consommation restent à mesurer.

## [0.3.2] - 2026-12-27

Corrections tirées de l'examen des 12 cartes d'une histoire complète (12 niveaux, volume Long, FLUX.3 en qualité haute, environ 6 h).

### Corrigé
- 🔤 **Enseignes couvertes de faux mots** (« CER RED CHRSES », « SADISTAS »…) : jusqu'à une vingtaine par carte sur l'avenue commerçante et la ruelle. Deux causes :
  - la consigne d'image faisait environ 2 750 caractères, et « sans lettres » était à la fin, où le modèle ne la lit plus ;
  - le lieu écrit par l'IA de texte parlait lui-même d'« enseignes lumineuses au néon ».
  La consigne est réécrite, courte (environ 1 600 caractères), avec « aucune personne » au début ; les enseignes, affiches et panneaux du lieu sont remplacés par des tubes lumineux avant le dessin, « rue commerçante » et « boutiques » par des vitrines, les devantures des lieux commerçants (et seulement eux) reçoivent des stores en toile unis, et l'IA de texte ne doit plus parler d'enseignes ni d'affiches. Résultat : plus aucun faux mot dans les lieux sans commerces ; dans les rues commerçantes et les galeries marchandes, il en reste quelques-uns, petits, sur environ un tronçon sur trois (contre 12 à 20 par carte avant).
- 🧍 **Personnages peints dans le décor** (un passant au milieu de la ruelle) : plus aucun sur les nouvelles cartes.
- 🪜 **Marche de trottoir à chaque jonction** : FLUX ne place pas le bas du mur à la même hauteur d'un tronçon à l'autre (de 1 019 à 1 084 px sur 1 400 dans la ruelle). Le studio repère maintenant la limite mur / sol de chaque tronçon et les aligne avant de les assembler ; le sol continue au même niveau d'un bout à l'autre.
- 🧱 **Jonctions visibles** : la consigne de raccord demandait un pilier au milieu ; le modèle peignait alors un gros pilier ou un pan de mur nu et flou (2 jonctions sur 6 dans l'avenue). Elle demande maintenant que le décor continue (mêmes étages, fenêtres, devantures, lampes), sans pan de mur nu : sur 3 jonctions d'essai, la façade est prolongée et la coupure ne se voit plus.
- 🧱 **Jonctions encore visibles** (une colonne plus claire, un changement de teinte, ou un grand pan de mur uni) :
  - la bande repeinte prend la lumière et le contraste de ses voisins, progressivement de gauche à droite ;
  - l'esquisse donnée à l'IA prolonge le décor de chaque côté (étagères, carreaux, vitrines) au lieu d'un dégradé, qu'elle transformait en mur uni ;
  - le fondu de la bande passe de 64 à 112 px ;
  - le studio mesure si la jonction se voit encore et, si oui, fait un second tirage avec une autre esquisse (l'IA locale rend la même image pour la même esquisse, quelle que soit la graine) et garde le meilleur.
  Mesure sur un quai de métro en qualité haute : 5 jonctions sur 7 ne se distinguent plus du reste du décor ; 2 restent visibles là où deux tronçons voisins ont un décor très différent (canalisations dorées d'un côté, carrelage blanc de l'autre).
- 🚇 **Rails et eau entre le mur et le sol** (quai de métro « traversé par des rails », docks « au bord d'un fleuve ») : FLUX les peignait sur le sol où l'on se bat, ou en tranchée à une hauteur différente dans chaque tronçon, d'où de grosses marches aux jonctions. Le lieu est maintenant nettoyé de ces mentions et le sol va jusqu'au pied du mur ; le métro et les docks restent reconnaissables (carrelage, néons, conteneurs, grues).
- 🚪 **Couloirs en perspective** au milieu d'un tronçon : le tronçon « ouverture vers le fond » est remplacé par un grand élément du lieu posé contre le mur.

- 🛢️ **Tonneau enflammé hors décor** : sur une carte peinte par l'IA, le logiciel n'ajoute plus de flammes automatiques. Leurs supports (tonneau, applique, chandelier), dessinés à plat, juraient avec la peinture. Le choix est grisé et expliqué dans l'éditeur ; les flammes posées à la main restent possibles.
- 🌧️ **Pluie absente du haut de l'écran et par bandes** : les gouttes reprises du niveau 3 y sont posées sous le bas de la carte, parce que la caméra de ce niveau descend. Sur nos cartes, elles n'atteignaient pas le haut de l'écran et laissaient des trous entre leurs groupes. Les rideaux de pluie du jeu sont maintenant posés à la hauteur de l'écran, tous les 125 px (l'écart du jeu), sur toute la largeur de la carte. Vérifié en jeu : la pluie tombe partout, du haut de l'écran jusqu'au sol.
- 🧍 **Personnage peint dans le décor** (cartes créées avec la 0.3.1) : la consigne d'image commence maintenant par « le lieu est désert ». Aucune personne n'apparaît sur les 12 cartes de l'histoire d'essai ; les cartes déjà créées gardent le leur tant qu'elles ne sont pas redessinées.
- 🚪 **Grille qui s'ouvre trop tard, puis prisonniers enfermés** : elle s'ouvrait après la première attente de la vague, c'est-à-dire une fois le premier groupe battu. Ouverte dès l'arrivée, elle libérait ses prisonniers 0,1 s après l'ordre d'ouverture, sans les mettre d'abord en attente comme le niveau 2-1, et se refermait 1 s plus tard : ils restaient derrière les barreaux toute l'étape. Maintenant, au rythme du niveau 2-1 : mise en attente, ouverture 1,5 s après l'arrivée (la cellule est alors à l'écran), libération, fermeture à 3,4 s, puis le reste de la vague. Vérifié en jeu : la cellule apparaît fermée avec ses prisonniers, la grille s'ouvre, ils sortent, elle se referme sur une cellule vide.
- 🔊 **Grille et bruit de porte de cellule hors sujet** : la grille est la cellule de prison du jeu, avec le bruit de sa porte. Elle pouvait être tirée au hasard dans n'importe quel lieu, par exemple un chantier ou un entrepôt. Les histoires et le tirage automatique ne la proposent plus que dans une prison ou un commissariat (règle aussi donnée à l'IA). Elle reste disponible à la main dans l'éditeur.
- 🧱 **Cellule mal fermée** : l'ouverture peinte derrière la grille faisait la largeur du sprite, qui inclut la place où la grille coulisse. Il restait donc un vide à droite des barreaux. Elle fait maintenant la largeur de la grille fermée.
- 🏟️ **Retour à la Survie d'origine impossible** (« Image de la carte introuvable pour : Intérieur d'un dojo japonais… ») quand les arènes de la survie précédente avaient été mises à la corbeille : les arènes que la nouvelle survie n'utilise pas sont maintenant retirées avant l'écriture. Si une survie choisie utilise une arène dont le dossier a disparu, le message le dit et indique quoi faire (✏️ Modifier la survie ou remettre le dossier).

### Changé
- Le dessin par tronçons est passé du studio au cœur du logiciel (`MapPainter`), pour qu'il soit le même partout et vérifiable par les tests.

### Vérifié
- En jeu (copie d'essai) : la nouvelle « Ruelle Sombre 2 » jouée par NIVEAUX PERSO ; le décor est net à l'écran, à l'échelle des personnages, et le trottoir est à la hauteur où ils marchent.
- En jeu (copie d'essai), « Boulevard Éclairé 2 » joué par NIVEAUX PERSO avec la pluie et une grille : pluie sur tout l'écran, grille ouverte à l'écran, prisonniers sortis, cellule bien fermée.

### Limites connues
- L'IA d'images respecte mal les interdictions : une personne ou quelques faux mots peuvent encore apparaître sur une carte. Il suffit alors de redessiner cette carte seule.
- Les cartes créées avec une version précédente gardent leurs défauts tant qu'elles ne sont pas redessinées.

## [0.3.1] - 2026-12-26

### Ajouté
- ✨ **Case « Qualité haute »** à côté de chaque création d'image (Histoires ➜ Créer automatiquement, éditeur de niveau, arènes de Survie et « Une arène par lieu »). Cochée, la carte est repassée à 1 400 px de haut (la taille des cartes du jeu) par morceaux de 1 024 px, avec une consigne de peinture détaillée et douce dans l'esprit des décors de SOR4, au lieu d'un simple agrandissement.
- ⏱️ **Temps estimé** sous la case, recalculé selon ce qui est choisi : nombre de niveaux, volume (nombre d'étapes, donc longueur des cartes), modèle d'images, avec et sans qualité haute. Le message de confirmation avant de générer une histoire donne aussi ce total.

### Changé
- La qualité haute marche aussi avec 🌟 FLUX.3 klein : le ✨ 9B (ou le ⚡ 4B) est chargé pour ce passage. Sur une image de FLUX.3, il repasse à la force 0,6 (à 0,35, il la recopiait presque à l'identique).
- Réglages : « Finition haute définition » renommée en « Qualité haute » (même réglage que la case).

### Mesuré (RTX 3060 12 Go)
- Qualité haute : environ 18 à 20 s par morceau avec le 9B ; un tronçon de 3 258 px = 8 morceaux ≈ 2 min 30, chargement compris.
- Exemple affiché par le studio : 6 niveaux en volume Normal avec le 4B ≈ 23 min, ou ≈ 1 h 09 en qualité haute. Avec FLUX.3, environ 10 min par niveau, ou 25 à 30 min en qualité haute (estimation).
- Limite : le gain est réel mais modeste. Les contours s'adoucissent et les matières sont mieux peintes, mais le dessin d'ensemble reste celui du modèle.

## [0.3.0] - 2026-12-26

### Changé
- 🧱 **Niveaux peints par tronçons** (IA locale). Avant, chaque image prolongeait la précédente en la recopiant : sur un long niveau (21 300 px = une dizaine de copies), le décor dérivait, les mêmes poubelles et portes revenaient, les couleurs se délavaient, et la perspective changeait entre la 1re image et les suivantes. Désormais :
  - chaque tronçon (environ 3 260 px) est une **image entière du lieu**, sans recopier le précédent, et met en avant autre chose (grande entrée, vitrines, renfoncement avec caisses, partie technique, ouverture vers le fond, mur chargé de détails) ;
  - les couleurs du mur et du sol sont **accordées** entre tronçons ;
  - chaque **jonction est repeinte** sur une bande étroite (≈ 350 px) : la bande est d'abord fondue, l'IA y peint un raccord (mur, gouttière, porte) et le sol continue sans coupure.
- 🌟 **FLUX.3 klein dessine aussi les niveaux** : il peint les tronçons, et le ✨ 9B (ou le ⚡ 4B) fait les raccords, chargé automatiquement puis remplacé par FLUX.3 au dessin suivant. Sans 9B ni 4B sur le PC, rien n'est téléchargé en plein travail : les jonctions gardent un simple fondu.
- Consignes à l'IA : enseignes et néons **sans lettres ni mots** (FLUX.3 écrivait des mots lisibles).
- Réglages : « Nombre de tronçons par carte » (au lieu d'« images »).

### Mesuré
- Niveau de 4 tronçons (13 000 px) : tronçons FLUX.3 ≈ 1 min chacun, passage au 9B ≈ 25 s, raccords ≈ 30 s chacun, retour à FLUX.3 ≈ 20 s ; soit environ 6 min. Un niveau de 21 300 px (7 tronçons) : environ 11 min (estimation d'après ces mesures).

## [0.2.10] - 2026-12-25

### Ajouté
- 🖼️ **Liste des modèles d'images** dans Configuration initiale ➜ étape 4 (après « 🔌 Tester la connexion ») :
  - votre carte graphique et la place libre sur le disque des modèles ;
  - pour chaque modèle : chargé, sur le PC ou à télécharger (taille exacte), ce qu'il sait faire, sa durée, et 🎯 celui que vous avez choisi ;
  - ⭐ le modèle **conseillé pour votre PC** (12 Go ou plus : 🌟 FLUX.3 klein ; 8 à 12 Go : ⚡ 4B ; moins : avertissement) ;
  - « 📥 Télécharger et utiliser » ou « ✅ Utiliser ce modèle » en un clic, refusé s'il n'y a pas assez de place ;
  - les autres modèles de votre IA restent proposés (« Choisir »), à charger vous-même ;
  - si aucun modèle adapté n'est sur le PC, le studio le dit et propose le téléchargement du conseillé.
- 🌟 **FLUX.3 klein** (Q8_0) pris en charge : le plus beau, environ 1 minute par image. Il ne sait pas repeindre une zone : il dessine les arènes sans finition HD (inutile, il peint déjà net), et pour les niveaux le studio charge de lui-même le 9B (ou le 4B s'il n'est pas sur le PC).
- « 📥 Charger le modèle conseillé » charge désormais le modèle adapté à votre carte graphique, et plus toujours le 4B.

### Corrigé
- Finition HD : un modèle qui refuse de repeindre une zone n'est plus sollicité pour chaque morceau (arrêt au premier refus).

## [0.2.9] - 2026-12-25

### Ajouté
- 🎨 **Choix du modèle d'images** de l'IA locale (Réglages ➜ 🤖, « Modèle d'images local ») :
  - ⚡ **FLUX.2 klein 4B** : rapide (environ 1 min 30 pour une arène) ;
  - ✨ **FLUX.2 klein 9B** : décors plus riches et plus propres, vraie vue de côté, environ 2 fois plus lent, 12 Go de carte graphique.
  - Le studio charge lui-même le modèle choisi dans Unsloth Studio avant de dessiner (et le télécharge la première fois).

### Mesuré
- ⏱️ Niveau de 16 000 px (7 images + finition de 36 morceaux) : **4B** environ 7 min 30 (2 min 20 + 5 min 15), **9B** environ 18 min (5 min 40 + 12 min 40). L'estimation de la 0.2.8 (« 2 à 4 minutes » de finition pour un niveau) était trop basse ; textes corrigés.

### Corrigé
- Chargement d'un modèle : les messages ne se répètent plus, l'attente entre deux relevés est respectée, et l'étape de chargement s'affiche en français.
- Choisir dans le studio un modèle d'images non chargé ne servait à rien : Unsloth Studio dessinait sans le dire avec le modèle déjà chargé. Les modèles 4B et 9B sont maintenant chargés automatiquement ; pour un autre modèle non chargé, le studio prévient au lieu de dessiner avec le mauvais.

## [0.2.8] - 2026-12-25

### Amélioré
- 🖼️ **Images des cartes plus nettes** (IA locale). Elles manquaient de détails : l'IA les peint en 768 px de haut (656 px pour les morceaux qui prolongent une rue), puis le logiciel les étirait jusqu'aux 1 400 px d'une carte, en les adoucissant.
  - ✨ **Finition haute définition** : la carte finie est repassée par l'IA, morceau par morceau, à sa vraie taille et à faible force. Le dessin ne change pas, les traits et les textures deviennent nets. Environ 1 minute de plus pour une arène, 2 à 4 minutes pour un niveau. Réglable dans Réglages ➜ 🤖 (arènes et niveaux, arènes seulement, ou jamais).
  - 📐 Taille conseillée **2048x880**, le plus grand format que l'IA locale peint d'un coup : l'ancienne taille par défaut (1792x768) passe d'elle-même à 2048x880 ; une taille choisie par vous est gardée.
  - 🔍 Agrandissement plus fin (Lanczos au lieu de bilinéaire) avec une légère accentuation : vaut aussi pour vos propres images et les images d'OpenAI.

## [0.2.7] - 2026-12-25

### Corrigé
- 🎲 **Autre scène** dans l'éditeur d'arène : la description changeait, mais le nom et l'image restaient ceux de l'ancienne scène. Le nom suit maintenant la scène (un nom choisi par vous est gardé), et si l'image vient de l'IA, le logiciel propose d'en peindre une nouvelle ; sans nouvelle image (« Non », ou échec de l'IA), l'arène reste telle quelle.

## [0.2.6] - 2026-12-25

### Ajouté
- 🎲 **Arène au hasard** : lieu (parmi ceux qui ont encore de la place), scène, ambiance et objets au sol tirés au hasard ; l'IA peint l'image et l'éditeur s'ouvre tout rempli, prêt à enregistrer.
- 🎲 **Une arène par lieu** : une arène au hasard dans chaque lieu, peinte et enregistrée d'un coup, puis une survie « 🎲 Une arène par lieu » qui les joue toutes. Une panne de l'IA sur un lieu ne fait pas perdre les autres.
- 🎲 **Autre scène** dans l'éditeur d'arène : tire une autre scène du lieu pour la description donnée à l'IA.

## [0.2.5] - 2026-12-25

### Ajouté
- 🎪 **Pièges du lieu dans les arènes créées** : l'arène garde les pièges que le jeu tire au hasard pendant les vagues dans son lieu (lasers/presses/tapis roulants à l'usine, jets de feu et météores au volcan, boules à pointes et lance-flammes chez les gladiateurs, éclairs sur le porte-avions, boules/rochers sur lianes/flèches au temple), recalés sur le nouveau sol. Case **« Pièges du lieu, comme dans le jeu »**, cochée par défaut. L'arène du jeu prise comme modèle est la plus variée du lieu.
- 🔢 **Nombre d'arènes contrôlé** : 8 arènes au plus par lieu, celles du jeu comprises (la plus longue liste du jeu). Les cases d'un lieu plein sont grisées, le logiciel refuse d'en écrire plus. L'écran rappelle le rythme du jeu (le dojo, puis 4 niveaux de suite par lieu).

### Modifié
- ✨ **Images IA plus belles et dans le thème du lieu** : la description du lieu passe en tête de la demande (avant, le style l'écrasait et l'IA peignait souvent la même rue de vitrines), avec une consigne de rendu fini de jeu commercial (couleurs vives, lumière contrastée) qui interdit l'aspect croquis, hachures ou dessin à main levée, et une vue de côté de jeu de baston. Vaut pour toutes les cartes créées par l'IA.
- 🏟️ **Arène : l'IA d'abord** : la description est déjà remplie d'après le lieu choisi (dojo, rue rétro, usine, volcan, arène des gladiateurs, porte-avions, temple de la jungle) ; le dessin du logiciel devient « 🎨 Dessin rapide (pour essayer) ».
- Les arènes créées n'ont qu'un état de décor (celles de l'usine du jeu en ont 4).
- 🎨 **Plus de variété** : 3 scènes par lieu pour l'image IA (ex. dojo : salle de quartier, salle moderne avec vue sur la ville, cour de temple), tirées à chaque nouvelle arène ; décors plus riches, sans grandes surfaces vides.
- 🧭 **Image IA adaptée aux pièges** : la demande laisse la place aux pièges repris (bords dégagés pour les buses de lance-flammes, ciel visible pour les éclairs et les météores, lianes pour les rochers du temple, plafond à rails pour les presses).
- 🕹️ **Lieu rétro sans pièges repris** : la boule de l'alien de SOR2, en pixels d'époque, jurait sur un décor peint.
- 🇫🇷 Toutes les demandes envoyées à l'IA sont en français (les décors proposés des niveaux étaient encore en anglais).
- 📦 Le dépôt a déménagé vers l'organisation **Romain08000** (les liens et la recherche de mises à jour suivent ; l'ancienne adresse redirige).

### Corrigé
- 🔥 **Lance-flammes** : le feu sortait de nulle part (la buse fait partie du décor du jeu, absent des cartes créées). Les vraies buses animées du jeu sont maintenant posées dans le décor : 6 dans l'arène des gladiateurs (3 couloirs, des deux côtés), 2 par étape « lance-flammes » des niveaux, assez loin du bord pour rester à l'écran. Vérifié en jeu : le jet part bien de la buse.
- 🏟️ Arène du lieu rétro : le sol de l'arène modèle n'était pas reconnu (zones rangées sous « Zones »).

## [0.2.4] - 2026-12-25

### Ajouté
- 🗺️ **Créer des arènes de Survie** (page 🏟️ Survie ➜ 🗺️ Mes arènes) : une carte neuve, de la taille d'un écran, ajoutée à un lieu de la Survie (dojo du départ, usine, volcan, temple…). Même création que pour les niveaux : carte dessinée par le logiciel, image créée par l'IA, votre image ou un décor du jeu redessiné. On y ajoute une ambiance, des jets de lave et des objets posés au sol.
  - Le jeu garde ses vagues, sa musique, ses armes, ses objets cassables, ses bonus de fin de niveau et son portail : seul le décor change. Les points d'apparition des ennemis et les bonus sont recalés sur le sol de la nouvelle carte.
  - Dans une survie (📚 Mes survies), cochez les arènes à jouer ; elles s'ajoutent à celles du jeu, ou les remplacent dans leur lieu (« ne jouer que mes arènes »).
  - **▶️ Enregistrer et essayer** prépare une survie d'essai qui ne joue que l'arène, dans son lieu, et propose de lancer le jeu.
  - ✅ Vérifié en jeu, sur la copie d'essai : arène créée par les boutons de l'écran, au dojo du départ, carte dessinée (toit d'immeuble la nuit), vagues de la Survie qui arrivent et se battent normalement, objets posés au sol, trois bouches de lave, bonus de fin de niveau qui apparaissent une fois les vagues finies.
  - Limite : seuls les jets de lave sont proposés dans les arènes. Les jets de vapeur du niveau 5 ne s'affichent pas en Survie (vu en jeu).

## [0.2.3] - 2026-12-25

### Ajouté
- 🧱 **Assembler des décors du jeu** : dans la carte d'un niveau, le logiciel montre des morceaux de rue des niveaux de l'Histoire (là où le sol est plat) ; on les choisit dans l'ordre, il les redessine et les met bout à bout en une nouvelle carte. Les images viennent du jeu installé, lues sans le modifier.
- 🗡️ **Objets posés au sol** : 0 à 3 armes ou bonus par terre au début d'une étape, sans caisse à casser.
- 💨 **Pièges du jeu** : jets de vapeur (niveau 5) ou jets de lave (Survie), 1 à 3 par étape, qui jaillissent à tour de rôle. Les tirages au hasard (🎲, histoires, IA, analyse) en posent d'après le lieu ; les niveaux déjà installés sont réécrits automatiquement au démarrage.
- ✅ Vérifié en jeu : armes posées au sol, jets de vapeur et jets de lave posés sur le sol, carte assemblée (rues du niveau 1) parcourue normalement, lance-flammes qui partent du bord de l'écran au ras du sol.
- 🖼️ **Nombre d'images par carte** (Réglages ➜ 🤖 Intelligence artificielle) : automatique, ou de 2 à 12 images. Plus d'images allongent la carte et la rendent plus variée ; moins d'images vont plus vite.

## [0.2.2] - 2026-12-25

### Corrigé
- 🚪 **Grille de cellule au milieu de nulle part** : comme la porte défoncée, la grille qui s'ouvre était posée seule devant le décor. Le logiciel dessine maintenant une cellule derrière elle (mur en parpaings aux couleurs du décor, encadrement d'acier, intérieur sombre avec un néon) ; les ennemis attendent derrière les barreaux. Vérifié en jeu sur le chantier, et contrôlé sur les cartes actuelles qui ont une grille (station balnéaire, prison en révolte, casino). Vaut pour les niveaux créés, importés ou d'histoire ; les niveaux déjà installés sont réécrits automatiquement au démarrage.

### Modifié
- ✨ **Bulle « Mise à jour disponible »** : quand une nouvelle version existe, le bouton « Vérifier les mises à jour » devient une bulle colorée ; son **ⓘ** montre les nouveautés à venir, tirées du journal des modifications (toutes les versions sautées comprises). Un clic sur la bulle installe la mise à jour.

## [0.2.1] - 2026-12-25

### Corrigé
- 🚪 **Porte défoncée au milieu de nulle part** : la porte que Donovan enfonce était posée seule devant le décor (clôture, ciel). Le logiciel dessine maintenant une entrée en briques juste derrière elle dans la carte, la porte s'ouvre depuis son encadrement (vérifié en jeu sur le chantier) ; les niveaux déjà installés sont réécrits automatiquement au démarrage.

## [0.2.0] - 2026-12-25

Première version stable : menu perso, niveaux créés, flammes, poussière et glisser-déposer essayés dans le vrai jeu.

### Modifié
- 🔥 Au premier démarrage, les niveaux déjà mis dans le jeu sont réécrits automatiquement pour que leurs flammes apparaissent (correction de la 0.1.57), sans rien avoir à refaire.
- Versions plus espacées : les corrections seront regroupées.

## [0.1.57] - 2026-12-25

### Corrigé
- 🔥 **Flammes invisibles en jeu** dans les niveaux créés : elles étaient cachées derrière l'image de la carte. Elles brûlent maintenant sur leurs supports dessinés (vérifié en jeu sur le chantier).
- 🛑 Un niveau dont l'image de carte a disparu (dossier déplacé ou supprimé) faisait planter le jeu au chargement. Le logiciel s'arrête maintenant avant de toucher au jeu et nomme le niveau à vérifier.
- Script de captures : les niveaux suivent dans la copie de données (ils n'apparaissent plus « introuvables »).

## [0.1.56] - 2026-12-25

### Ajouté
- 📋 **Copier le diagnostic** (❓ Aide) : versions, état du menu perso et fin du journal, à coller dans un message au lieu d'une photo d'écran. Ni clé, ni mot de passe, dossier personnel masqué.
- 🔍 L'analyse des décors par l'IA place la grille, la porte ou le lance-flammes **sur l'étape la plus proche de l'endroit vu sur l'image**.
- Contrôle automatique des textes coupés pendant les captures, et script de captures avant publication (`tools/recette-captures.ps1`).

### Modifié
- 🎮 **Jeu mis à jour par Steam** : le logiciel le détecte avant le lancement, lance le jeu normalement et explique quoi faire, au lieu d'un message technique après coup.
- 📦 Exe deux fois plus léger (71 Mo au lieu de 152), compressé.
- Page Niveaux réorganisée en plusieurs fichiers (aucun changement visible).

## [0.1.55] - 2026-12-25

### Ajouté
- 🎮 **Plusieurs niveaux glissés d'un coup** dans « Histoire perso » : cochez-les, glissez une des lignes cochées sur un chapitre, tous suivent dans l'ordre. Bouton **🎮 Cochés ➜ histoire perso** pour les ajouter aux places libres.
- 🔍 **Analyse des décors** à l'import des cartes (proposée) et pour les niveaux cochés (**🔍 Analyser les cochés**) : ambiance, flammes avec supports dessinés et événements, seulement si le décor s'y prête. L'IA de conception regarde l'image quand elle le peut (Claude, OpenAI, Gemini, IA locale qui voit les images) ; sinon le nom du lieu sert, sans rien tirer au hasard. Récapitulatif par niveau.

### Corrigé
- Boutons sous « Mes niveaux » au texte coupé : un bouton par ligne, textes raccourcis.
- Choix d'après le lieu insensible aux accents (« egouts » d'un nom de fichier trouve « égout »).

## [0.1.54] - 2026-12-25

### Corrigé
- 🎮 **Entrées « HISTOIRE PERSO » et « NIVEAUX PERSO » absentes avec le jeu Steam** : lancé directement, SOR4.exe se relançait aussitôt par Steam, qui demandait de confirmer « -noonline ». Les entrées étaient ajoutées au premier lancement, qui se fermait, et non au jeu réellement ouvert. ▶ JOUER lance maintenant le jeu par Steam (« -applaunch »), et le logiciel suit un éventuel redémarrage du jeu (jusqu'à 3 minutes, le temps de cliquer « Continuer ») pour ajouter les entrées au jeu réellement ouvert.

## [0.1.53] - 2026-12-24

### Modifié
- 🧙 **Assistant de niveau : ce qui ne s'applique pas est grisé**, avec une phrase qui dit pourquoi :
  - 🔥 décor aux flammes déjà dessinées (Temple de l'île, Usine) : le choix des flammes est grisé, le jeu allume celles du décor ;
  - 🚩 décor choisi : le nombre d'étapes ne peut plus dépasser ce que le décor tient ;
  - 🧪 événements : grisés avec 2 étapes (aucune étape du milieu libre), limités à 1 avec 3 étapes.
- 🛠️ Éditeur de niveau : « Flammes automatiques » grisé sur un décor aux flammes dessinées.

## [0.1.52] - 2026-12-24

### Modifié
- 🧙 **L'assistant crée un niveau complet** : tous les choix de l'éditeur en une page — nom et longueur, **carte** (les 38 décors prêts à l'emploi en vignettes avec leur nom, 🔥 pour ceux qui ont des flammes dessinées ; ou carte dessinée par l'IA, votre image, carte dessinée par le logiciel), **ennemis** (difficulté, ennemis rétro, adversaire de fin précis ou aucun, contenu des objets cassables), **animations et événements** (d'après le lieu, aucun ou au choix). « ✅ Créer le niveau » télécharge le décor ou fait dessiner l'IA, remplit les étapes, enregistre le niveau, l'ajoute à « 🎮 Histoire perso » s'il reste une place et l'ouvre dans 🛠️ Niveaux. « ✏️ Préparer sans enregistrer » laisse vérifier avant.

## [0.1.51] - 2026-12-24

### Ajouté
- 🪄 **Animations choisies automatiquement** : une histoire générée (avec ou sans 🧠 IA), 🎲 Aléatoire et ✨ Image créée par l'IA choisissent l'ambiance, les flammes et 0 à 2 événements d'étape d'après le décor (pluie pour une ruelle pluvieuse, torches pour des égouts, grille pour un commissariat, lance-flammes pour une usine…). L'IA de conception les propose elle-même ; le logiciel écarte ce qui n'existe pas dans le jeu.
- 🖌️ **Supports de flammes dessinés par le logiciel** : appliques murales, chandeliers en laiton à trois bougies et braseros en tonneau, peints dans l'image de la carte au pixel où le jeu allume sa flamme (contour à l'encre, éclairage par la gauche, ombre, lueur chaude). Nouveau choix « Flammes automatiques » le long de la carte, et case « Dessiner aussi le support » pour une flamme posée à la main.
- 🏝️ **Flammes des décors prêts à l'emploi** : les 15 torches du temple de l'île et les 12 foyers de l'usine, repérés dans l'image, s'allument tout seuls.

### Corrigé
- 🎞️ Les animations ajoutées en 0.1.50 remplaçaient leur échelle d'origine (deux nombres à virgule) par des entiers : la pluie, les feuilles ou une flamme auraient pu s'afficher à une taille fausse. L'échelle du jeu est maintenant conservée, et seulement ajustée pour les flammes.

## [0.1.50] - 2026-12-24

### Ajouté
- 🎞️ **Animations du jeu sur les cartes neuves** (🛠️ Niveaux, sous l'aperçu de la carte) : une **ambiance** sur toute la carte (🌧️ pluie du niveau 3, 🍂 feuilles ou 🌸 pétales au vent du niveau 6, ✨ poussière) et des **flammes** posées d'un clic sur l'aperçu, là où l'image dessine un support (🔥 torche du bar de Diva avec sa lueur, 🕯️ bougies, 🛢️ feu de tonneau). Ce sont les animations du jeu, référencées par leur nom : aucun fichier du jeu n'est copié.
- 🧪 **Événement d'étape** (à l'essai) : 🚪 une grille de cellule (niveau 2) s'ouvre, des ennemis de l'étape en sortent puis elle se referme ; 💥 un Donovan défonce une porte (début du niveau 1) ; 🔥 deux lance-flammes du mode Survie aux bords de la zone de combat.
- 🎁 Page 🏟️ Survie et manuel : les améliorations de fin de niveau restent proposées comme dans la Survie d'origine, y compris avec une survie personnalisée.

## [0.1.49] - 2026-12-24

### Ajouté
- 🎮 **Deux entrées dans le menu principal du jeu**, sous « CHOIX DU NIVEAU » : **HISTOIRE PERSO** (votre histoire depuis le chapitre 1) et **NIVEAUX PERSO** (choix d'un de ses chapitres, affichés sous leurs vrais noms). « HISTOIRE » et « CHOIX DU NIVEAU » restent ceux du jeu d'origine. Les entrées sont ajoutées en mémoire au lancement par ▶ JOUER (SOR4.exe n'est pas modifié) ; le jeu démarre alors hors ligne, à la place de « Rejoindre en ligne ». Version du jeu inconnue : rien n'est modifié.
- 🧩 **Colonne « 🎮 Histoire perso »** dans la page Niveaux : glissez jusqu'à 12 niveaux, un par chapitre ; échange par glisser-déposer, retrait par ✖ ou en relâchant sur la liste. Les places libres gardent le chapitre d'origine du jeu de même rang. Bouton « 🎮 Mettre dans le jeu ».

### Modifié
- 📕 **« Histoire d'origine » retirée** des listes d'histoires (Accueil et page Histoires) : l'histoire d'origine du jeu n'est plus jamais remplacée, elle reste dans « HISTOIRE ».
- 📖 Une histoire de moins de 12 chapitres est **complétée par les chapitres d'origine** du jeu (elle était répétée jusqu'au 12e).
- ➕ « Seconde histoire (origine + chapitres en plus) » remplacée par « ➕ Nouvelle histoire ».

## [0.1.48] - 2026-12-24

### Ajouté
- 🏙️ **38 décors prêts à l'emploi** dans l'éditeur de niveau (rues, ruelle, commissariat, métro, casino, plage, usine, toits…), créés par l'IA en 21 000 px de large. Les vignettes sont dans le logiciel ; l'image complète (~5 Mo) est téléchargée au premier clic depuis la publication `fonds-v1`, vérifiée (taille et empreinte SHA-256), puis gardée sur le PC.
- 🗂️ **Histoire à partir de cartes existantes** : option « Reprendre des cartes déjà créées » (vos niveaux avec image et les décors prêts à l'emploi). Aucune image à créer : chaque niveau prend la carte la plus proche du décor imaginé.
- 📁 **Import en masse** : dans le dossier des niveaux, chaque sous-dossier qui ne contient que des images devient un nouveau niveau à « 🔄 Actualiser ».
- ↕️ **Glisser-déposer** pour changer l'ordre des niveaux dans la liste.
- 🔢 **N° de chapitre réel** devant chaque niveau : « Chapitre 3 » = le chapitre 3 affiché par le jeu dans « 🛠️ Mes niveaux » ; « Hors histoire » au-delà de 24 niveaux ; « 🎮 dans le jeu : chapitre N » pour l'histoire jouée. Si « Mes niveaux » est l'histoire jouée, le jeu suit aussitôt le nouvel ordre.
- ☑️ **Suppression en masse** : une case par niveau, « Tout cocher », « 🗑️ Supprimer les niveaux cochés » (avec confirmation ; dossiers mis dans `_corbeille`).
- 🧳 **Export et restauration de la configuration** (Réglages, onglet 📁) : un fichier `.sor4config.zip` avec réglages, joueurs, histoires, survies et niveaux (images en option). Les clés de l'IA n'y sont jamais. Copie de secours avant chaque restauration, sans doublon.

### Corrigé
- 🧱 **Cartes IA vues de face** : plus de rue ou de couloir qui s'enfonce au loin, ni de cases de bande dessinée dans la carte. Le décor est demandé comme un mur de fond parallèle à l'image, et l'image de départ ne garde plus la tache claire qui devenait un point de fuite.
- 🛣️ **Sol continu d'une image à l'autre** : chaque image d'une carte prolonge le vrai sol de la précédente (même matière, même couleur, joints alignés) au lieu d'inventer le sien.
- 🏢 **Façades plus variées** le long d'une carte IA (autres bâtiments, portes et détails à chaque image).
- 🧭 Audit de l'interface : libellés, infobulles et noms lus par les lecteurs d'écran ; confirmation avant de quitter un niveau modifié.

## [0.1.47] - 2026-12-24

### Corrigé
- 🎨 **Cartes IA locales plus belles et fidèles au lieu** : depuis la 0.1.39, la 1re image partait toujours de la même esquisse (rue de façades roses), et toute la carte en héritait, quel que soit le lieu. Elle est maintenant dessinée librement d'après la description (couleurs, ambiance, décor du thème), puis redessinée avec la ligne du sol imposée ; les images suivantes la prolongent comme avant.
- 🪵 **Sol adapté au lieu** (parquet, marbre, bitume…) au lieu d'un trottoir partout, y compris dans les intérieurs.

## [0.1.46] - 2026-12-24

### Modifié
- ⚡ **« Enregistrer et jouer » rapide** : seul le niveau enregistré est mis dans le jeu, toujours en **chapitre 1 (« Les rues »)** — quelques secondes au lieu de réécrire jusqu'à 24 cartes (plusieurs minutes, ~7 Go de mémoire). « 💾 Enregistrer » seul ne réécrit plus « Mes niveaux » dans le jeu.
- 🔢 **N° devant chaque niveau** dans la liste (ordre de création, = chapitre dans « 🛠️ Mes niveaux »), et « 🎮 dans le jeu : chapitre 1 » sur le niveau à l'essai.

## [0.1.45] - 2026-12-24

### Corrigé
- 🛠️ **« Au plus 24 chapitres »** en jouant un niveau quand on en a créé plus de 24 : le jeu n'accepte que 24 chapitres, et « Mes niveaux » en mettait un par niveau. Elle garde maintenant les 24 plus récents, toujours avec le niveau que vous voulez jouer (le numéro du chapitre affiché en tient compte).

## [0.1.44] - 2026-12-24

### Corrigé
- 🌀 **Aperçu de la carte** : mettre (ou retirer) un boss dans la dernière étape ne mettait pas l'aperçu à jour : il montrait encore « SORTIE » et la légende du portail alors que le niveau se termine à la mort du boss. L'aperçu est redessiné aussitôt.
- 👑 **Plus de bout de carte inutile après le boss** : quand un boss termine le niveau, la dernière étape va jusqu'au bout de la carte (la place du portail n'est gardée que sans boss).

## [0.1.43] - 2026-12-24

### Ajouté
- 🎲 **Étapes au hasard** (page Niveaux, « Étapes et ennemis ») : bouton **🎲 Aléatoire** sur chaque étape (ennemis, nombre, arrivée, côté, objets cassables et contenu, selon la place de l'étape) et **🎲 Tout le niveau au hasard** (de plus en plus dur, adversaire de fin dans la dernière étape).

## [0.1.42] - 2026-12-23

### Corrigé
- 🧵 **Raccords des cartes IA locales** : l'esquisse de chaque image suivante avait une cassure au raccord (l'IA la recopiait, surtout au sol). Elle est maintenant continue au raccord, sans reflet du décor précédent (plus d'effet miroir).
- 🛣️ **Sol plus détaillé** : trottoir en dalles inégales et fissurées, bordure, caniveau, chaussée tachée avec plaques d'égout et marquage effacé, dans l'esquisse comme dans la demande d'image ; fini le sol uni.
- 🏷️ Les boss portent leur nom (« Shiva », « Mr. Y ») dans la liste des ennemis d'une étape.

### Modifié
- 🔀 **Ennemis variés au fil du niveau** : chaque étape privilégie les ennemis absents des étapes précédentes, et les variantes les plus fortes n'arrivent qu'en fin de niveau.

## [0.1.41] - 2026-12-23

### Ajouté
- 👑 **Adversaires de fin variés** : chaque niveau d'une histoire se termine par un adversaire différent, choisi selon sa place dans l'histoire et la difficulté — d'abord des ennemis coriaces (Tetsu, Goro, Heart, Rookie, Queen, Baabo…), puis les boss (Diva, Commissaire, Nora, Estel, Barbon, Shiva, Kalaas, Mariah, Max, les doubles d'Axel, Blaze, Adam, Floyd et Cherry, DJ K-Washi, Mr. Y, Ms. Y). Il arrive en dernier, jamais deux fois dans la même histoire.
- 🧟 **Tous les ennemis SOR4** : Electra, Stiletto, Queen, Tania, Wayne, Vulture, l'adjoint et le lieutenant (rangés dans les dossiers des boss du jeu, ils étaient ignorés) rejoignent les histoires et la page Niveaux ; Kalaas et Mariah (les « Diva » du feu et du poison) et les doubles des héros rejoignent les boss.
- 🗒️ La demande d'histoire envoyée à l'IA liste chaque famille avec ses personnages et leur vie ; l'IA peut en nommer certains. Le logiciel remplace ce qui est trop fort pour le niveau (crescendo garanti).

### Modifié
- 🏁 **Fin du niveau à la mort du boss** (« Stage clear », comme dans le jeu) : plus de dernière étape avec le portail 🌀 quand la dernière étape contient un boss.
- ❤️ **Barre de vie du boss en bas de l'écran**, comme dans le jeu (pour un ennemi ordinaire choisi comme adversaire de fin, le logiciel utilise une copie marquée « boss »).

## [0.1.40] - 2026-12-23

### Modifié
- 🇫🇷 **Demandes envoyées à l'IA en français** : la demande de conception d'une histoire (Gemini, Groq, Claude, OpenAI ou locale) et le style des images sont rédigés en français, ainsi que la description du décor de chaque niveau. Essayé avec Groq et avec FLUX.2 klein : réponses et images correctes. Une demande déjà personnalisée par vos soins reste telle quelle (↩️ Reprendre la demande automatique pour passer à la version française).

## [0.1.39] - 2026-12-23

### Corrigé
- 🖼️ **Cartes dessinées par l'IA locale** (Unsloth Studio) : les images d'une carte ne sont plus dessinées chacune de son côté. Chaque image **prolonge la précédente** (l'IA reprend la fin de l'image d'avant et dessine la suite) : plus de cassure ni de changement de teinte à la jointure.
- 📏 **Ligne du sol identique dans tous les niveaux** : la 1re image part d'une esquisse vue de face (façades, bordure du trottoir, sol) qui place le pied des façades juste au-dessus de la bande où l'on se bat. Fini les ruelles en perspective où les personnages semblaient marcher sur les murs.
- 🎨 Demande d'image revue : décor strictement de côté, sans point de fuite, sol plat sur le tiers bas.

## [0.1.38] - 2026-12-23

### Ajouté
- 🚀 **Configuration initiale** : une page qui guide, dans l'ordre, les réglages à faire une fois, chacun avec son état (✅ / ➖) et un tutoriel : dossier du jeu, mod Rage Bots, clé gratuite **Groq** ou **Gemini** (liens vers les sites, marche à suivre, **💾 Enregistrer et tester** en un clic), **Unsloth Studio** (téléchargement, guide, adresse, clé, **🔌 Tester la connexion**, **📥 Charger le modèle d'images conseillé** FLUX.2 klein 4B Q4_K_M avec barre de téléchargement), modèles conseillés, dossier des niveaux.
- 🧙 **Assistant de création** : niveau, histoire ou survie en quelques questions ; la page de création s'ouvre déjà remplie, rien n'est créé sans clic.
- 📝 **Demande envoyée à l'IA**, visible et modifiable : demande de conception d'une histoire et style des images (Histoires, Niveaux). Grisée et tenue à jour tant qu'elle est automatique ; **✏️ Écrire ma propre demande** / **↩️ Reprendre la demande automatique**.
- ❓ **Aide** : le manuel est mis en forme (titres, listes, gras), avec ses captures d'écran et un sommaire cliquable.

### Modifié
- 🧭 **Nouvelle mise en page** : menu rangé en 4 groupes (Démarrer, Jouer, Créer, Régler) ; pages longues découpées en onglets (Réglages : Jeu, Survie, Intelligence artificielle, Dossiers et sauvegardes ; Histoires : Histoire jouée, Mes histoires, Créer automatiquement ; Niveaux : Mes niveaux, Dossier des niveaux).
- 🛠️ **Niveaux** : la liste est à gauche, le niveau choisi à droite ; changer de niveau ne change que la partie droite, la page ne saute plus.
- 🔠 Textes plus petits et plus réguliers (titres, sous-titres, champs) ; les listes déroulantes et champs ne dépassent plus du cadre, ils rétrécissent avec la fenêtre ; le texte des cases à cocher passe à la ligne.
- 📖 **Manuel**, **README** et captures d'écran refaits pour cette version.

## [0.1.37] - 2026-12-23

### Ajouté
- 🆓 **IA gratuites pour imaginer les niveaux** : Gemini (Google) et Groq, avec une clé gratuite (Réglages ➜ 🤖). Modèle au choix, par défaut `gemini-2.5-flash` et `openai/gpt-oss-120b`. Un service surchargé (503) est réessayé tout seul deux fois.
- Page Histoires : une case IA grisée dit pourquoi, et comment l'activer.

### Corrigé
- Message d'erreur illisible quand Gemini refuse une demande.

## [0.1.36] - 2026-12-23

### Ajouté
- **📁 Dossier des niveaux** : chaque niveau créé a son sous-dossier (au nom du niveau) avec son image `fond.png` et ses réglages `niveau.json`, par défaut dans `Documents\SOR4 Mod Studio\Niveaux`. Les nouveaux niveaux et les histoires générées y vont. Page Niveaux : **📂 Ouvrir le dossier**, **➕ Nouveau sous-dossier** (à remplir d'images de décor, mises bout à bout dans l'ordre de leur nom) et **🔄 Actualiser** (un sous-dossier d'images devient un nouveau niveau ; un dossier copié, un niveau à part ; un dossier disparu est signalé). Réglages : **📁 Changer…** le dossier (les niveaux y sont copiés, l'ancien reste intact). Un niveau supprimé va dans `_corbeille`. Les niveaux d'avant sont rangés automatiquement.
- **🔌 État de l'IA locale** (Réglages) : joignable ou non, clé acceptée ou non, liste des modèles d'images et de texte avec ceux qui sont chargés, à choisir directement. L'état s'affiche aussi dans la carte 🪄 des Histoires, et une création est refusée avec un message clair si aucun modèle d'images n'est chargé.

### Corrigé
- Page Niveaux : cocher « ✨ Image créée par l'IA » lançait la création tout de suite ; elle ne part plus qu'avec le bouton **✨ Créer l'image**.

## [0.1.35] - 2026-12-23

### Ajouté
- **🪄 Générer automatiquement une nouvelle histoire** (page Histoires) : de 2 à 12 niveaux, créés de zéro sur des cartes neuves, en crescendo. Vous choisissez la difficulté (facile à mania) et le volume (4 à 8 étapes par niveau). Comme dans le jeu d'origine : d'abord des Galsia et des Donovan, puis la police, Diamond, Raven, Gold, les karatékas, Big Ben et l'Élite ; des variantes plus fortes au fil de l'histoire ; des groupes plus gros qui arrivent des deux côtés ; un mini-boss au milieu des niveaux avancés ; un boss du jeu différent à la fin de chaque niveau ; des objets cassables à chaque étape. En option : ennemis rétro dans la 2e moitié.
- **🤖 Intelligence artificielle** (Réglages, facultatif) : une IA d'images (IA locale compatible OpenAI, par exemple FLUX.2 klein dans Unsloth Studio, ou OpenAI) crée le décor des cartes à partir d'une description ; une IA de texte (Claude d'Anthropic, OpenAI ou IA locale) imagine les niveaux d'une histoire (noms, décors, familles d'ennemis, boss), toujours vérifiés contre les listes du jeu. Les clés sont chiffrées pour votre compte Windows (DPAPI), jamais écrites en clair ; l'adresse de l'IA locale se règle dans le logiciel.
- **✨ Image créée par l'IA** dans la carte d'un niveau (page Niveaux) : une description, puis « Créer l'image ». Plusieurs images sont assemblées en une longue rue avec un fondu.
- **🏟️ Survie** (nouvelle page) : des survies personnalisées qui remplacent le contenu du mode Survie du jeu (même menu, mêmes arènes, mêmes ennemis et bonus). Réglages : force des vagues au départ, montée en puissance, plafond, pause entre vagues, étoiles à chaque niveau, armes de l'arène, niveaux de boss en plus (🧪), soin entre les niveaux. Modèles Détente, Marathon, Boss, Brutale. « 🏟️ Survie d'origine » remet le jeu normal.

### Modifié
- **Moins de marche sans ennemis** : sur une carte longue, le logiciel ajoute des **étapes de relais** entre vos étapes (mêmes ennemis, un peu moins nombreux), pour ne jamais marcher plus d'environ un écran sans combattre. Un nouveau niveau propose 5 étapes au lieu de 3. Les niveaux déjà créés sont réécrits automatiquement.
- **Butin varié** : les objets « vie et argent » ou « de tout » sont tirés au sort avec des proportions proches du jeu (surtout pommes et argent, poulets plus rares), jamais deux fois le même objet de suite dans une étape. Le tirage est fixe pour un niveau donné.

## [0.1.34] - 2026-12-23

### Ajouté
- **Histoires** : rappel qu'il faut un emplacement de sauvegarde vide pour jouer une histoire depuis le chapitre 1 (un emplacement déjà avancé reprend à son chapitre, par exemple le 12e).

## [0.1.33] - 2026-12-23

### Modifié
- **Sortie des cartes neuves = portail du mode Survie** 🌀 (même image animée que dans le jeu), posé sur la sortie. Il remplace le cercle, les flèches et le mot SORTIE dessinés sur la carte en 0.1.32, retirés. Le portail est une copie, sans sa condition « mode Survie seulement » ; le portail d'origine n'est pas modifié. À confirmer en jeu (🧪).

## [0.1.32] - 2026-12-23

### Ajouté
- **Sortie visible sur les cartes neuves** : un cercle lumineux au sol (façon portail du mode Survie) avec une colonne de lumière, trois flèches jaunes et le mot SORTIE, dessinés sur l'image de la carte. Rien n'est ajouté aux données du jeu.

### Modifié
- **Sortie plus proche du dernier combat** : environ 8 unités de marche après la dernière zone de combat au lieu d'environ 16 (fin de niveau sans ennemis raccourcie de moitié). Les cartes installées sont réécrites automatiquement.

## [0.1.31] - 2026-12-23

### Corrigé
- **Plantage après « Stage clear » dans une histoire de moins de 12 chapitres** (même erreur « IndexOutOfRangeException … on_next ») : le jeu compte toujours 12 chapitres. Une histoire plus courte est maintenant répétée jusqu'au 12e chapitre (chapitre 1 = 1er chapitre de l'histoire, puis on reboucle). Réécrite automatiquement au lancement. À confirmer en jeu (🧪).

## [0.1.30] - 2026-12-23

### Corrigé
- **Plantage du jeu à la sortie d'une carte neuve** (« IndexOutOfRangeException … ChallengeOrCampaign.on_next ») : la sortie demandait seulement « niveau suivant », et le jeu cherchait alors un 2e niveau dans le chapitre. Elle fait maintenant comme toutes les fins de chapitre du jeu (1-3, 2-3… Boss Rush) : « Stage clear », fin de chapitre, puis suite. Les cartes installées sont réécrites automatiquement. À confirmer en jeu (🧪).

### Ajouté
- **Histoires** : les niveaux qui terminent un chapitre sont marqués 🏁. Un chapitre doit finir par l'un d'eux (sinon le jeu planterait à la sortie) et une carte neuve se place en dernier : le logiciel l'explique et refuse d'enregistrer sinon. Une nouvelle histoire commence par un niveau 🏁.

## [0.1.29] - 2026-12-23

### Ajouté
- **Contenu des objets cassables** (cartes neuves) : en plus de la vie et de l'argent, on peut y mettre des ⭐ étoiles, des 🍗✨ poulets dorés, des 🔪 armes variées, 🎁 un peu de tout (vie, armes, étoile), ou 🎯 un objet précis choisi parmi une trentaine d'armes et bonus du jeu (couteau, katana, épée de feu, hache, grenade, shurikens, sabre laser…). L'aperçu de la carte montre le contenu de chaque objet.

## [0.1.28] - 2026-12-23

### Corrigé
- **Histoires** : les niveaux sur carte neuve n'apparaissaient pas dans la liste des niveaux à ajouter à un chapitre (seuls les niveaux du jeu et les anciens niveaux 0.1.22 y figuraient). Ils sont maintenant proposés dans le groupe « Mes niveaux », sous la forme « 🛠️ Nom (carte neuve, N étape(s)) ».

## [0.1.27] - 2026-12-23

### Ajouté
- **Niveaux sur carte neuve : objets cassables et ravitaillement.** Chaque étape peut recevoir de 0 à 8 objets du jeu (tonneau, grosse caisse, caisse militaire, poubelle, sac poubelle, vase, tonneau explosif) contenant au choix un peu de tout, des pommes, des poulets, de l'argent ou rien. Ils apparaissent dans l'aperçu ; les réglages rapides en posent 2 à 4. Les niveaux existants en reçoivent 2 par étape (tonneaux, contenu varié).

### Corrigé
- **Sortie des cartes neuves qui ne se déclenchait pas** : elle était collée au bord droit de la dernière zone, à moitié hors de portée, et ne couvrait que la moitié haute du sol. Elle est maintenant placée comme dans le niveau 1-2 du jeu (bien à l'intérieur de la zone, sur toute la profondeur du sol) et se déclenche dès qu'on y entre. À confirmer en jeu (🧪).
- Les cartes déjà installées sont réécrites automatiquement au lancement.

## [0.1.26] - 2026-12-23

### Modifié
- **Niveaux sur carte neuve** : les ennemis arrivent désormais comme dans les niveaux du jeu, l'un après l'autre (un tiers de seconde d'écart) au lieu de tous au même instant, et chaque vague reste ouverte 10 s après sa dernière action. Les niveaux du jeu n'utilisent jamais plus de 2 apparitions au même instant ; 0.1.25 en faisait jusqu'à 6, et un essai en jeu a montré des ennemis qui arrivaient sans fin. Correction probable, à confirmer en jeu (🧪).
- Les cartes déjà installées sont réécrites automatiquement au lancement du logiciel.

## [0.1.25] - 2026-12-23

### Corrigé
- La correction de la 0.1.24 ne s'appliquait qu'en enregistrant à nouveau un niveau : un jeu déjà modifié par la 0.1.23 continuait de planter au démarrage. Au lancement du logiciel, les fichiers du jeu sont désormais réécrits automatiquement avec la correction.

## [0.1.24] - 2026-12-23

### Corrigé
- **Niveaux sur carte neuve** : le jeu plantait au démarrage (« No parameterless constructor found for DecorObject ») dès qu'une carte neuve était installée. Dans les objets du décor et du niveau, le champ qui indique le type précis de l'objet était écrit après les champs communs ; le jeu exige qu'il vienne en premier. L'ordre est maintenant celui des fichiers du jeu, et un test le vérifie.

## [0.1.23] - 2026-12-23

### Modifié
- **Niveaux** 🛠️ refaits : un niveau se joue désormais sur une **carte entièrement neuve**, sans rien reprendre d'un niveau du jeu (ni décor, ni ennemis).
  - **La carte** : image dessinée par le logiciel (ville au coucher du soleil) ou votre propre image (PNG/JPG), mise à 1 400 px de haut. Aperçu avec le sol (réglable par deux curseurs), les zones de combat et la sortie.
  - **Étapes** (1 à 12) : la caméra s'arrête, les ennemis arrivent, « GO » quand tous sont battus.
  - **Ennemis par étape** : une ligne par type (nombre + ennemi, boss compris), arrivée par groupes de N / un par un toutes les N secondes / tous d'un coup, côté d'arrivée.
  - Boutons **🙂 Calme / 😠 Normal / 🔥 Intense** pour remplir une étape d'un coup.
  - L'image est découpée en carreaux de 1 024 px et ajoutée aux textures du jeu (table 08) à l'enregistrement, puis retirée quand le niveau est supprimé.

### Notes
- Les niveaux de la 0.1.22 restent jouables et supprimables, mais ne se modifient plus.
- Aucune image du jeu n'est utilisée ni distribuée : la carte dessinée est produite par le logiciel. Rien n'a encore été essayé en jeu (🧪).

## [0.1.22] - 2026-12-23

### Ajouté
- **Niveaux** 🛠️ : nouvelle page pour créer ses niveaux.
  - **Étapes et fonds de carte** : un niveau enchaîne de 1 à 8 étapes ; chaque étape reprend la carte d'un niveau du jeu (décor, sol praticable, caméra, vagues). Chaque fond indique son nombre d'ennemis et s'il a un boss.
  - **Ennemis** : ceux d'origine, ou ceux que vous cochez parmi 76 ennemis (SOR4 et rétro). Chaque type d'ennemi de la carte devient l'un des ennemis cochés.
  - **Nombre d'ennemis** : de × 0,5 à × 3. Les vagues gardent leur rythme ; l'estimation du total s'affiche.
  - **Boss de fin** : 12 boss au choix (versions « Survie »). Il remplace le boss de la dernière étape, ou arrive avec la dernière vague.
  - **▶ Jouer** prépare l'histoire « 🛠️ Mes niveaux » (chapitre 1 = 1er niveau…) et propose de lancer le jeu.
- Page Histoires : les étapes de vos niveaux peuvent aussi être placées dans n'importe quelle histoire (groupe « Mes niveaux »).

### Notes
- Le jeu d'origine n'est pas modifié par un niveau : ses étapes sont ajoutées à côté des niveaux du jeu. Rien n'a encore été essayé en jeu (🧪).

## [0.1.21] - 2026-12-23

### Ajouté
- **Histoires** 📖 : nouvelle page pour créer ses propres histoires en enchaînant des niveaux du jeu (niveaux de l'histoire, niveaux bonus rétro, Boss Rush et arènes de Survie à l'essai), chapitre par chapitre.
  - **➕ Seconde histoire** : part de l'histoire d'origine, à laquelle on ajoute des chapitres après le 12e (à l'essai : le jeu ne les affiche peut-être pas) ou dont on change les chapitres.
  - **➕ Histoire entièrement nouvelle** : chapitres et niveaux au choix, jusqu'à 24 chapitres de 8 niveaux.
  - Plusieurs histoires peuvent être enregistrées. Les seuils de score d'un chapitre ajouté reprennent ceux du 12e.
- **Accueil : « Histoire jouée »** : on choisit l'histoire d'origine ou l'une de ses histoires avant de cliquer sur JOUER. Le menu du jeu ne change pas : dans le jeu, mode Histoire, puis le chapitre.
- Revenir au jeu d'origine garde les histoires créées.

## [0.1.20] - 2026-12-23

### Modifié
- **Personnages : raccourcis propres à chaque personnage.** Les 5 raccourcis génériques de la 0.1.19 (Cheveux, Peau, Haut, Bas, Chaussures) étaient imprécis : Roo n'a pas de chaussures mais en proposait, Blaze n'offrait ni jupe ni bottes. Chaque personnage jouable (22, de SOR1 à SOR4) a désormais ses vraies pièces, relevées une à une sur son dessin : par exemple Blaze « Cheveux, Peau, Brassière, Veste, Jupe, Ceinture, Bottes, Bijoux », Roo « Pelage, Short, Gants, Bandages, Collier », Adam « Débardeur, Gants, Bretelles, Lunettes, Pantalon, Genouillères, Bottes, Motifs des bottes ».
- **Zones respectées** : chaque image du personnage est découpée selon ces pièces, en tenant compte de leur couleur et de leur place sur le corps. Deux pièces de la même couleur (jupe et bottes rouges de Blaze, cheveux et pantalon noirs) restent séparées, et seule la pièce choisie change de couleur. Les tenues 2 à 4 reprennent le découpage de la tenue d'origine.
- La création d'une tenue utilise tous les cœurs du processeur.

## [0.1.19] - 2026-12-23

### Ajouté
- **Personnages : raccourcis de parties** 💇 Cheveux, ✋ Peau, 👕 Haut, 👖 Bas, 👟 Chaussures, repérés automatiquement sur l'aperçu, avec la couleur actuelle de chaque partie. Le clic direct sur le personnage reste disponible pour les détails (gants, ceinture…). Quand plusieurs parties partagent les mêmes couleurs dans le jeu, le raccourci l'indique (« Bas + Chaussures »).

### Modifié
- Dans l'image « Avant », le reste du personnage devient aussi transparent : une partie noire ou grise choisie se distingue mieux.

## [0.1.18] - 2026-12-22

### Ajouté
- **🎨 Personnages : couleurs partie par partie.** Un clic sur une partie du personnage dans l'image « Avant » (cheveux, veste, pantalon, peau…) la sélectionne : elle reste en couleur, le reste pâlit. La palette lui donne sa nouvelle couleur ; un clic sur une autre partie garde la précédente. Liste des parties modifiées (reprendre, ✖ annuler). Les parties noires, grises et blanches se recolorent aussi.

### Modifié
- **Ombres cohérentes** : le recoloriage suit une courbe de tons. La couleur moyenne de la partie devient la couleur choisie, le noir reste noir, le blanc reste blanc, et chaque ombre ou reflet garde sa place (plus d'aplat ni de reflets écrasés). Bords de zone fondus.
- La partie est repérée par ses aplats et ses ombres voisines (rampe de couleurs, y compris en pixel art) ; une pièce voisine d'une autre couleur n'est pas prise.

## [0.1.17] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 11e étape** : en 0.1.16, la frappe touche, s'enchaîne et l'arme est dans la main (constaté en partie, avec une hallebarde). Pendant la préparation (genou levé), l'arme passait en diagonale : elle reste désormais à l'horizontale, à la hanche comme debout, pendant tout le coup. **Non vérifié en partie.**

## [0.1.16] - 2026-12-22

### Corrigé
- **🧪 Essai Shiva (SOR4), 10e étape** : en 0.1.15, l'arme passait encore un peu au-dessus de la paume et n'était tenue que par son extrémité (constaté en partie). Elle est descendue et reculée pour être dans la main. **Non vérifié en partie.**

## [0.1.15] - 2026-12-22

### Corrigé
- **🧪 Essai Shiva (SOR4), 9e étape** : en 0.1.14, la frappe horizontale fonctionne, mais l'arme était dessinée un peu au-dessus et en avant de la main (constaté en partie). Elle est recalée sur la main tendue. **Non vérifié en partie.**

## [0.1.14] - 2026-12-22

### Ajouté
- **🎨 Palette de couleurs** dans la page Personnages, à la place des curseurs « teinte » et « luminosité » : grand carré (intensité et clarté), barre des teintes, code Hex à taper ou copier, grand aperçu, **couleurs assorties** (analogues, complémentaire, complémentaires divisées, triadiques) et **couleur au hasard**. En cliquant sur une pastille, la palette part de la couleur d'origine de cette zone ; la tenue prend ensuite exactement la couleur choisie, ombres et reflets gardés.

### Modifié
- **🧪 Essai Shiva (SOR4), 8e étape** : la frappe avec arme fonctionne (constaté en partie en 0.1.13). L'arme est désormais tenue **à l'horizontale**, pointe vers l'avant, pendant la poussée, comme le coup de couteau d'Axel, au lieu d'être verticale. **Non vérifié en partie.**

## [0.1.13] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 7e étape** : en 0.1.12, le lancer fonctionne (geste d'origine, constaté en partie) et le premier coup est bien la frappe avec arme, mais les coups suivants de la série redevenaient des coups de main, arme figée à la hanche. Désormais, chaque appui sur la frappe rejoue la frappe avec arme, comme Axel avec un tuyau. Les coups sautés et spéciaux ne changent pas. **Non vérifié en partie.**

## [0.1.12] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 6e étape** : en 0.1.11, Shiva tenait bien l'arme, mais (1) il frappait avec la main (« Claw ») sans que l'arme bouge, et (2) en lançant l'arme, il ne faisait plus aucun geste : son animation de lancer n'a que 2 images immobiles. Son vrai geste de lancer d'origine est celui du ramassage (genou levé puis poussée de paume), avec des points d'arme dessinés par les auteurs du jeu. (1) La frappe avec arme reprend ce geste sans lâcher l'arme : elle suit sa main jusqu'à la poussée. (2) Le lancer reprend le geste d'origine complet. **Non vérifié en partie.**

## [0.1.11] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 5e étape** : en 0.1.10, Shiva garde enfin l'arme, bien placée dans sa main debout et en marchant (constaté en partie le 22/12). En revanche, pendant ses coups l'arme se dessinait à ses pieds, et pendant les coups sautés elle restait en l'air. Cause : ses images de coups n'ont pas de « point d'arme » (l'endroit où le jeu dessine l'arme tenue). La case leur donne maintenant celui de l'image précédente, à défaut celui de sa position debout : l'arme reste dans sa main, sans suivre le geste. **Non vérifié en partie.**

## [0.1.10] - 2026-12-22

### Ajouté
- **🔄 Bouton « Vérifier les mises à jour »** sous le numéro de version, à gauche : cherche tout de suite une nouvelle version sans fermer l'appli. Si une version existe, l'appli propose aussitôt de l'installer ; sinon elle indique « Vous avez la dernière version » ou l'absence de connexion. (Jusqu'ici, la vérification ne se faisait qu'au démarrage.)

## [0.1.9] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 4e tentative** : en 0.1.8, Shiva ramassait bien l'arme en s'accroupissant, mais elle retombait devant lui dès qu'il se relevait (vidéo du 22/12). Cause trouvée : ses animations debout, marche, saut, atterrissage, rattrapage et coups reçus commencent par un ordre « lâcher l'arme » ; chez Axel, cet ordre n'existe que dans les lancers et les coups spéciaux. La case le retire de ces animations-là. Les lancers, les coups spéciaux et les saisies le gardent, comme chez Axel. Réglages réécrits automatiquement au démarrage. **Non vérifié en partie.**

## [0.1.8] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 3e tentative** : en 0.1.7, Shiva faisait toujours son geste de lancer et l'arme tombait à ses pieds (constaté en partie le 22/12). Ce geste, « PickupWeapon », n'est cité nulle part dans les données : le jeu le cherche par son nom. La case le renomme, pour que le jeu utilise le ramassage ordinaire de Shiva (« Pickup », le même type de geste qu'Axel ou Roo). Réglages réécrits automatiquement au démarrage. **Non vérifié en partie.**

## [0.1.7] - 2026-12-22

### Modifié
- **🧪 Essai Shiva (SOR4), 2e tentative** : en 0.1.6, Shiva lançait toujours l'arme aussitôt malgré la case (constaté en partie le 22/12, modification bien présente dans le jeu). En comparant avec Roo (SOR3) : les autres personnages ramassent avec un geste « Pickup » sans événement, alors que Shiva a un geste à lui, « PickupWeapon », dont une image contient l'ordre de lâcher l'arme. La case retire maintenant cet ordre seulement ; ses lancers à la touche restent. Les réglages déjà appliqués sont réécrits automatiquement au démarrage. **Non vérifié en partie.**

## [0.1.6] - 2026-12-22

### Corrigé
- **Mise à jour en boucle** : la 0.1.5 publiée se présentait encore comme « 0.1.4 ». Après la mise à jour, l'appli proposait donc de nouveau la 0.1.5, sans fin. Le numéro affiché vient maintenant d'un seul endroit.
- **Reprise en Survie** : après une première partie, l'appli pouvait croire qu'une nouvelle partie commençait plusieurs fois par seconde, et ne plus faire revenir le personnage dans cette partie. Corrigé, avec un test reproduisant le relevé du 22/12.

## [0.1.5] - 2026-12-21

### Ajouté
- **🧪 Essai : Shiva (SOR4) garde les armes** (Réglages, carte des armes). D'origine, Shiva lance l'arme dès qu'il la ramasse. Avec cette case, il la garde en main et frappe avec son geste d'attaque habituel (le jeu n'a aucune image de lui tenant une arme : l'arme peut flotter près de lui). Deux réglages propres à Shiva sont remis à 0 et un coup « frappe avec arme » lui est ajouté. Désactivé par défaut. **Non vérifié en partie.**

### Corrigé
- La carte des armes ne disait rien de Shiva (SOR4) : elle indique maintenant qu'il lance les armes d'origine.

## [0.1.4] - 2026-12-21

### Ajouté
- **🔁 Reprise en Survie** (page Réglages) : en mode Survie, à chaque mort, le personnage revient sur place, avec un nombre de reprises par partie (curseur) et un minimum d'étoiles (jusqu'à 25). L'appli agit dans la mémoire du jeu pendant la partie, sans modifier aucun fichier ; elle n'agit qu'en Survie. Pris en compte tout de suite, sans « Appliquer ». Les reprises s'affichent dans la barre du bas. Vérifié en partie le 21/12 (3 réapparitions) ; le retour des étoiles après une mort a été corrigé ensuite et reste à confirmer en partie.
- **👊 Ennemis** : dégâts de leurs coups (25 % à 200 %) et vie (25 % à 300 %), boss compris. Les projectiles (couteaux lancés, tirs) gardent leurs dégâts.
- **🍗 Nourriture et 🔨 armes** : soin de la nourriture jusqu'à 300 %, solidité des armes jusqu'à 500 %. Les objets à usage unique ne changent pas.
- **🎚️ Profils en un clic** : Détente, Famille, Difficile, Jeu d'origine. Ils remplissent les curseurs ; « Appliquer » les écrit dans le jeu.
- **🗂️ Vos parties** : copie de la sauvegarde du jeu (`Save.bin`) en un clic, et retour à une copie. La sauvegarde actuelle est toujours copiée avant un retour. Jeu fermé obligatoire.
- **🎨 Page Personnages** : nouvelle apparence pour une tenue d'un personnage jouable, soit en changeant ses couleurs (aperçu avant/après, plusieurs couleurs), soit avec vos propres images retouchées (export, contrôle du nom et de la taille de chaque image). La tenue s'installe comme un mod d'images, limité à cette tenue ; on la retire depuis la page Mods.

### Corrigé
- Curseurs centrés loin de leur libellé (pages Réglages et Joueurs).
- Version affichée en haut à gauche restée à « 0.1.0 ».

### Testé
- Tests automatiques : réglages sur les vrais fichiers du jeu, reprise en Survie sur une fausse mémoire, copies de sauvegarde, tenues.
- Sur le PC, copie de test du jeu : page Réglages (captures), création d'une tenue d'Axel recoloriée de bout en bout (290 images). **Pas encore vu en partie** : ennemis, nourriture, armes, tenues.

## [0.1.3] - 2026-12-21

### Ajouté
- **Vérification des mises à jour** : au démarrage, l'appli consulte les versions publiées sur GitHub (dépôt désormais public, sans clé). Si une version plus récente existe, un bouton **⬆️ Mettre à jour** apparaît en bas à droite : téléchargement, vérification de la taille et de l'empreinte SHA-256 publiées, remplacement de l'exe, redémarrage. En cas d'échec, l'ancienne version reste en place. Sans Internet, rien ne s'affiche.

## [0.1.2] - 2026-12-21

### Corrigé
- **Réglages pas mis à jour après une nouvelle version** : en 0.1.1, les coups d'arme de Roo n'étaient ajoutés qu'après un nouveau clic sur « Appliquer ». Le jeu gardait donc le fichier écrit par la 0.1.0 (Roo ramasse l'arme sans pouvoir s'en servir). Désormais, au démarrage, si les réglages du jeu ont été écrits par une version précédente, l'appli les réécrit toute seule (le jeu doit être fermé). Coups d'arme de Roo vérifiés en partie après réécriture des réglages.

### Ajouté
- Numéro de version dans le titre de la fenêtre et dans le journal.

## [0.1.1] - 2026-12-20

### Corrigé
- **Armes pour tous, Roo** : Roo ramassait l'arme mais ne pouvait ni frapper ni la lancer. Ramasser ne suffit pas : le jeu a aussi besoin des « coups avec arme » du personnage, et Roo n'en avait aucun. Ses animations d'arme existent pourtant dans le jeu (dessinées avec ses propres sprites) : l'appli lui ajoute maintenant les 5 coups d'arme correspondants (frapper au tuyau, au couteau, lancer au sol et en l'air), recopiés à l'identique depuis Axel (SOR3). Un coup n'est ajouté que si l'animation du même nom existe chez le personnage.

### Connu
- **Shiva (SOR3)** : le jeu ne contient aucune animation d'arme pour elle. Elle peut ramasser une arme mais pas s'en servir ; l'appli le signale au lieu d'inventer une animation.
- Correctif de Roo vérifié en partie le 21/12/2026 : Roo frappe et lance les armes.

## [0.1.0] - 2026-12-20 (compléments de la préversion)

### Ajouté
- **Mods de textures (images PNG)** : les archives GameBanana qui ne contiennent que des dossiers de PNG (prévues pour les explorateurs de textures) s'installent désormais. Avant, l'import échouait avec « Cette archive ne contient aucun fichier du jeu à installer ».
  - Chaque image est associée à une texture du jeu (`data/texture_table*`) par son chemin dans l'archive, en retirant un à un les dossiers de tête (`SOR3roo/animatedsprites/…`), puis par nom de fichier unique, dossier apparenté (`portrait` ↔ `portraits`, `icon` ↔ `retro_icons`) ou dossier commun aux autres images.
  - Rapport d'import : textures reconnues, ambiguës (non installées), inconnues et fichiers ignorés (lisez-moi…).
  - Bouton **« 🎯 Remplace quel personnage ? »** : choix manuel du dossier du jeu (liste des dossiers `animatedsprites/…/spr…`, suggestions en tête) quand les noms ne suffisent pas, par exemple « Shiva v5 » (`shiva001.png` existe pour SOR2, SOR3 et SOR3 japonais).
  - Les images sont converties au format du jeu (XNB `Texture2D`, RGBA à alpha prémultiplié, compressé en DEFLATE brut). Les dimensions du PNG sont gardées telles quelles.
  - Installation **par ajout** à la fin de `data/textures*` et mise à jour de la seule table : les 2,9 Go ne sont jamais réécrits. À la première activation, la table est sauvegardée et la longueur + le SHA-256 du gros fichier sont notés.
  - Plusieurs mods de textures se combinent : tout est reconstruit depuis l'origine, dans l'ordre de la bibliothèque ; si deux mods remplacent la même texture, le plus récent l'emporte et le conflit est signalé.
  - Désactivation et « Revenir au jeu d'origine » : table restaurée, `textures*` tronqué à la longueur d'origine, puis SHA-256 vérifié (en tâche de fond, avec progression).
  - Si `textures*` avait déjà été modifié par un autre outil, cet état est pris comme « origine » et l'appli le signale.
  - Bibliothèque : type « Textures (n images) » et bouton « 📋 Rapport ».
- Décodage/encodage PNG par **StbImageSharp 2.30.16** (licence « Unlicense OR MIT »).
- Petite boîte de dialogue au thème de l'appli (OK, Oui/Non, choix dans une liste), à la place des fenêtres Windows blanches.

### Corrigé
- Listes déroulantes (tri du catalogue, choix des joueurs…) : thème sombre, y compris la liste ouverte, texte lisible.
- Onglets « Ma bibliothèque » / « Catalogue GameBanana » : thème sombre au lieu du style Windows blanc.
- Petits boutons ronds (à côté de « Installer ») : l'emoji s'affichait comme un cercle blanc vide. Ils utilisent maintenant un glyphe de Segoe Fluent Icons / Segoe MDL2 Assets, avec une infobulle.
- Messages d'avertissement et de confirmation : fenêtre sombre de l'appli, centrée sur la fenêtre principale.
- Contenu des onglets de la page Mods invisible pour l'accessibilité (lecteurs d'écran, automatisation) : le modèle d'onglets nomme maintenant sa zone de contenu.
- Page Joueurs : texte des listes déroulantes invisible (blanc sur blanc).

### Modifié
- README : vraies captures Windows à la place des maquettes.

### Connu
- Seules les images **PNG** sont prises en charge. Les images ambiguës ne sont pas installées tant que le personnage n'est pas choisi.
- Un mod de textures ne peut pas être actif en même temps qu'un mod qui remplace `texture_table*` ou `textures*` en entier : le second désactive le premier.
- Chaque (dés)activation réencode toutes les images des mods de textures actifs (≈ 12 ms par image mesurés sous Linux) ; la première activation lit en entier `data/textures` (2,9 Go) pour le SHA-256.
- Si Steam met à jour ou répare le jeu pendant qu'un mod de textures est actif, la troncature est refusée (fichier plus court qu'attendu) : vérifiez l'intégrité dans Steam puis réactivez le mod.
- Vérifié sous Windows sur une copie du jeu : thème, dialogues, catalogue, installation du mod « Axel SoR1 HD » (46/46 textures), activation, puis retour au jeu d'origine (empreintes identiques à l'origine). **Pas encore vérifié en jeu.**
- Page Joueurs : le curseur « Ils mangent quand leur vie descend sous… » est mal aligné (à droite de son libellé).

## [0.1.0] - 2026-12-20 (base)

Première version utilisable : mods, réglages maison, joueurs et bots, tout depuis une seule fenêtre.

### Ajouté

#### 🎮 Jeu, sauvegarde et restauration
- Détection automatique de Streets of Rage 4 dans Steam : registre et toutes les bibliothèques (`libraryfolders.vdf`). La version installée (`buildid`) est lue. Vous pouvez aussi choisir le dossier vous-même ; ce choix est mémorisé.
- L'Accueil affiche l'état du jeu : *jeu d'origine*, *modifié par SOR4 Mod Studio* ou *modifié par un autre outil*. Le jeu d'origine du build 10813006 est reconnu par son empreinte.
- Sauvegarde automatique de chaque fichier avant sa première modification, dans `%LOCALAPPDATA%\SOR4ModStudio\sauvegardes\<build>\`. Un manifeste JSON indique pour chaque fichier son chemin, son empreinte SHA-256, sa taille et sa date.
- Repérage d'une copie du jeu d'origine laissée par un autre outil (`data\bigfile_*backup`). L'appli peut l'utiliser comme référence « jeu d'origine » : elle en fait une copie et ne la modifie jamais.
- Bouton « Revenir au jeu d'origine » : chaque fichier est recopié puis vérifié par SHA-256, et les fichiers ajoutés par l'appli sont supprimés.
- Écriture sûre : passage par un fichier temporaire, remplacement atomique, puis relecture de contrôle. L'appli refuse d'écrire tant que `SOR4.exe` tourne.

#### 🧩 Mods
- Bibliothèque de mods dans `%LOCALAPPDATA%\SOR4ModStudio\mods\`, avec activation, désactivation et désinstallation.
- Import des archives `.zip`, et aussi `.7z` et `.rar` grâce à SharpCompress (licence MIT). Par bouton ou par glisser-déposer.
- Classement automatique du contenu : `bigfile`, `texture_table*`, `textures*`, autres fichiers de `data\`, fichiers de `x64\` (par exemple le mod Rage Bots). Les fichiers inutiles (lisez-moi, images) sont ignorés et les chemins dangereux refusés.
- Un seul mod « bigfile » actif à la fois. Les mods qui ne touchent pas aux mêmes fichiers se combinent.
- Avertissement si le mod a été importé pour une autre version du jeu. Le bigfile d'un mod est aussi contrôlé (entrées manquantes).
- Si `SoR4Bots.ini` existe déjà chez vous, il est gardé tel quel quand on installe Rage Bots.

#### 🍌 Catalogue GameBanana
- Liste des mods de Streets of Rage 4 (jeu 8173), avec vignettes, auteur, catégorie, « j'aime » et nombre de vues.
- Tri : les plus téléchargés, les plus récents ou les plus aimés. Recherche par mot-clé et pagination.
- Téléchargement dans l'appli, avec barre de progression et suivi des redirections, puis installation dans la foulée.
- Choix du fichier quand un mod en propose plusieurs.
- Nexus Mods : bouton « Ouvrir Nexus Mods », puis import de l'archive téléchargée.

#### 🎛️ Réglages maison
- « Ramasser les armes », personnage par personnage (cases pré-remplies depuis le jeu), et bouton « Armes pour tous ».
- Option « Dr Zan garde les vraies armes » : il ne les transforme plus en boule d'énergie.
- Vie maximale des personnages jouables, de 50 % à 300 %.
- Les réglages partent toujours du fichier de base (original ou mod actif). Ils ne se cumulent donc jamais.

#### 👥 Joueurs et bots
- Page Joueurs avec 4 cartes colorées (J1 bleu, J2 rouge, J3 vert, J4 jaune). Pour chacune : humain ou bot, personnage parmi les 21 jouables, vie en %, armes oui ou non.
- La vie et les armes sont des réglages du personnage, pas du joueur. Si deux joueurs choisissent le même personnage avec des réglages différents, un avertissement s'affiche et les réglages du joueur au plus petit numéro s'appliquent.
- Prise en charge du mod tiers « Rage Bots » par son fichier `x64\SoR4Bots.ini` uniquement ; les DLL ne sont jamais touchées. Réglages possibles :
  - bots J2 à J4 : personnage, tenue et agressivité (Low, Normal ou High) ;
  - niveau des bots (Facile ou Normal) ;
  - ramassage des objets, lancer d'armes et attaques spéciales ;
  - seuil de vie pour manger.
- Modification de l'INI au plus près : commentaires, ordre, fins de ligne CRLF et clés inconnues sont conservés. L'INI est sauvegardé avant la première modification.
- Bouton « Appliquer et jouer ».

#### 🖥️ Application
- Interface WPF en français : palette néon (orange, rouge, violet), gros boutons, petites animations.
- Pages Accueil, Mods, Joueurs, Réglages et Aide (avec le manuel intégré).
- Bandeau permanent « Campagne solo uniquement ».
- Bouton ▶ JOUER : lance `steam://rungameid/985890`, ou `x64\SOR4.exe` en secours.
- Un seul fichier `SOR4ModStudio.exe` autonome (win-x64), avec son icône.
- Journal des erreurs : `%LOCALAPPDATA%\SOR4ModStudio\journal.txt`.

#### 🔬 Cœur technique (`Sor4.Core`)
- Lecture et écriture du `bigfile` : le flux décompressé réécrit est identique à l'octet près.
- Arbre protobuf générique sans schéma, qui conserve les octets des champs non modifiés.
- Lecteur des tables de textures (`texture_table`, `02`, `08`).
- Tests unitaires xUnit. Ceux qui ont besoin des fichiers du jeu sont ignorés quand ces fichiers sont absents.

### Modifié
- Le script de recherche `docs/bf.py` est déplacé dans `tools/research/bigfile_probe.py`.

### Connu
- **Rien n'a encore été testé sous Windows ni en jeu** : l'interface et les fichiers produits restent à valider sur un vrai PC.
- Les captures du README sont des maquettes, pas de vraies captures.
- Les dégâts des ennemis et la reprise en mode Survie ne sont pas encore disponibles (phase 4).
- Un seul mod « bigfile » à la fois ; la fusion de plusieurs mods viendra dans une version suivante.
- La vie et les armes sont communes à tous les joueurs qui prennent le même personnage. Le clonage de personnage viendra avec l'assistant personnage (phase 5).
- Les liens `nxm://` de Nexus Mods ne sont pas encore gérés (phase 3).
- Les archives `.7z` et `.rar` protégées par mot de passe sont refusées.
