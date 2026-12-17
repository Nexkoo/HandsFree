# Historique de HandsFree

Les numéros correspondent aux versions de l’application. Les installateurs sont produits localement. Un tag source ne signifie pas qu’un binaire signé est disponible sur GitHub.

## 1.8.2

- Premier lancement et installation : les boutons passent sous le texte, dans le sens de la lecture, après les choix de l’étape, et grandissent. Le bouton **Continuer** de l’étape du micro est toujours en noir. Plusieurs personnes ne l’avaient pas vu.
- Le test de vitesse ne bloque plus la fenêtre après le premier lancement ni après un changement de modèle. Il se lance quand la fenêtre est fermée près de l’horloge. En attendant, la carte graphique est utilisée si elle existe. **Mesurer** le lance tout de suite.
- La première dictée se fait avec le modèle choisi, comme dans Handy. Pendant son téléchargement, l’étape attend et la progression reste en bas de la fenêtre. Un modèle déjà installé sert tout de suite. **Sans téléchargement** garde Whisper Tiny.
- Le raccourci par défaut devient **Ctrl + Espace** pour les nouvelles installations. Une configuration existante garde le sien.

## 1.8.1

- Version pour le Microsoft Store, **HandsFree Voice**, éditée par MCMinelab. Le Store la signe, ce qui évite le blocage du Contrôle intelligent des applications, et installe les nouvelles versions. `build.ps1` produit le paquet `HandsFree-Voice-1.8.1-x64.msix` en plus de l’installateur.
- Dans cette version, le démarrage avec Windows passe par le Store, les données sont rangées dans le dossier de l’application et supprimées avec elle, et la mise à jour par GitHub disparaît des réglages. Si la version GitHub est aussi installée, les réglages proposent de la désinstaller.
- L’application cible le SDK Windows 10.0.22000 pour accéder au démarrage du Store. Elle grandit d’environ 25 Mo. La version GitHub ne change pas de comportement.

## 1.8.0

- Installation en un clic, dans une fenêtre aux couleurs de HandsFree. Le trait du logo se dessine à mesure que les fichiers sont copiés, puis l’application s’ouvre au même endroit. Le raccourci du Bureau n’est plus proposé ; celui du menu Démarrer reste créé.
- Premier lancement en quatre étapes : micro, modèle, première dictée, fin.
- Le trait du logo réagit en direct à la voix pendant l’essai du micro. Un micro muet, trop faible ou absent est signalé.
- La première dictée est réelle : même raccourci, même moteur et même écriture que dans les autres applications. L’écran précise que cet essai utilise le petit modèle fourni et quel modèle plus précis prendra le relais.
- Le raccourci fonctionne par défaut en mode **Basculer** : un appui pour parler, un autre pour terminer. Les réglages existants ne changent pas.
- Lien de téléchargement fixe et `scripts\stats.ps1`, qui lit les téléchargements comptés par GitHub. L’application n’envoie rien de plus.
- Dépôt rangé par dossiers : `src`, `installer`, `assets`, `docs`, `licenses` et `scripts`.
- Au démarrage avec Windows, la fenêtre ne reste plus affichée en noir : seule l’icône apparaît.
- Garder le raccourci enfoncé ne relance plus la dictée en boucle.
- Si les touches restent enfoncées dans ce mode, HandsFree explique qu’un seul appui suffit. À la fin, le texte attend jusqu’à dix secondes qu’elles soient relâchées.
- Désinstallation dans le même style, avec le choix d’effacer les modèles ou les données personnelles.
- La fenêtre s’adapte à la hauteur des petits écrans.

## 1.7.0

- Mises à jour intégrées : HandsFree cherche une nouvelle version au démarrage puis chaque jour, la télécharge et vérifie son empreinte. **Installer** la met en place et rouvre l’application. Rien ne s’installe sans clic ni pendant une dictée. La recherche automatique se désactive dans **Réglages → Application**.
- Menu de l’icône près de l’horloge redessiné : état du raccourci, copie de la dernière dictée, choix du modèle et du micro, mise à jour et réglages. Un clic gauche ouvre la fenêtre.
- L’installateur attend la libération des fichiers avant de les remplacer, au lieu de risquer une installation incomplète.

## 1.6.1

- Téléchargements dans un bandeau au bas de la fenêtre, dont le bord supérieur sert de barre de progression. **Pause** garde la place et la partie reçue, **Reprendre** continue, **Annuler** supprime la partie reçue et passe au suivant.
- Durée maximale d’écriture réglable de 0,1 à 3 secondes en mode progressif, dans **Réglages → Sortie**. La valeur par défaut reste 0,4 seconde. Échap arrête une écriture en cours.
- Menus déroulants, détails des modèles et changements de page animés. Les animations suivent le réglage de Windows.
- Le contour bleu n’apparaît plus après un clic. Il reste affiché au clavier.
- Liens simplifiés : le soulignement répond à la souris, sans fond gris.
- Section **Essai** retirée du dictionnaire. Mention RGPD sous « Tout reste sur ce PC ».
- Dans une petite fenêtre, les noms des modèles ne sont plus écrasés.

## 1.6.0

- Nouvelle identité en noir et blanc autour du logo : fenêtre, icônes, zone de notification et installateur. Titres en Literata et textes en Source Sans 3, fournis avec l’application.
- Menu réduit à cinq pages. La comparaison s’ouvre depuis Modèles. **Quitter** se trouve dans Réglages et dans le menu de l’icône près de l’horloge.
- Accueil en une page : raccourci, modèle, langue, micro et vitesse, chacun avec son action.
- Page Modèles en liste. Le modèle conseillé vient en premier, les langues et les vitesses se déplient à la demande.
- Réglages, dictionnaire et historique présentés par groupes. Toutes les options de la 1.5.0 sont conservées.
- Capsule redessinée : ligne rouge pendant l’écoute, ligne blanche calme pendant la transcription. Le texte provisoire passe du vert au gris.
- Barre de titre intégrée à la fenêtre, avec les dispositions d’ancrage de Windows 11.

## 1.5.0

- Premier lancement simplifié : langue du système, carte graphique et modèle conseillé sont détectés. Un bouton installe le modèle et lance l’application.
- Téléchargements en arrière-plan, l’un après l’autre, avec vitesse, temps restant, pause et reprise. La dictée reste disponible, puis le nouveau modèle prend le relais.
- Reprise automatique après une coupure de connexion. Un téléchargement interrompu peut être repris ou supprimé, même après un redémarrage.
- Test du micro avec niveau sonore et accès aux réglages Windows si aucun son n’arrive.
- Première dictée sur carte graphique plus rapide d’environ une seconde après le chargement du modèle.
- Un modèle conseillé trop lent sur le PC est signalé et un modèle plus léger est proposé. Le raccourci interrompt un test de vitesse pour laisser dicter.
- L’installateur propose de fermer HandsFree pendant une mise à jour. Ce comportement s’applique à partir d’une version 1.5.0 déjà installée.

## 1.4.0

- 75 modèles au catalogue, dont les 31 mis en avant par Handy : Cohere, Parakeet, Canary, Qwen3-ASR, Voxtral, Granite, SenseVoice, Fun-ASR, GigaAM, Nemotron, Moonshine, Whisper et d’autres.
- Nouveau moteur transcribe.cpp 0.6.0 dans le processus isolé. Tous les modèles du catalogue utilisent le CPU ou une carte graphique Vulkan, y compris Parakeet.
- Une centaine de langues dictées, selon le modèle. Détection automatique aussi pour les modèles qui n’en disposent pas.
- Texte en continu sans découpage avec les modèles compatibles.
- Page Modèles avec recherche, filtre par langue, taux d’erreur, vitesse, licence et recommandation selon la langue et le PC.
- Dictionnaire transmis aussi à Parakeet, Qwen3-ASR, Granite et Fun-ASR. Textes sans espaces pour le chinois, le japonais ou le thaï. « Um » conservé en allemand et en portugais.
- Les modèles déjà installés et les réglages sont conservés. Un modèle qui ne se charge pas affiche la cause réelle.

## 1.3.1

- Réglages regroupés par section, avec une partie À propos.
- Comportement Auto du raccourci : appui court pour basculer, appui long pour maintenir. Saisie du raccourci en appuyant sur les touches.
- Envoi automatique par Entrée ou Ctrl+Entrée, espace finale, copie du texte dans le presse-papiers.
- Coupure du son du PC pendant l’enregistrement. Capsule masquable.
- Déchargement du modèle après 15 minutes ou 1 heure, démarrage masqué, icône de notification facultative.

## 1.3.0

- Option « Transcrire pendant que je parle », désactivée par défaut. Segments coupés aux pauses, attente réduite après le relâchement, insertion finale unique.
- Texte affiché dans la capsule, masquée dans les captures et les partages d’écran. La capsule ne prend plus le focus au clic.
- Parakeet Ultra recommandé sans carte graphique adaptée. Tester Parakeet ne modifie plus les réglages GPU de Whisper.
- Découpe audio adaptée au bruit ambiant. Une coupe demande une pause de 300 ms ou, à défaut, le moment le plus calme.
- Un échec GPU ne désactive plus durablement l’accélération. Les corrections s’appliquent aussi au texte récupéré après une coupure du micro.
- Dictionnaire : saisir seulement le mot attendu. Recherche par prononciation, sigles épelés compris, et indice fourni à Whisper. Le remplacement exact reste possible.
- Écriture progressive en 0,4 seconde au maximum visé : début tapé, suite collée pour les textes longs. Modes « Collage direct » et « Frappe seule » au choix.
- Banc `--bench-live` pour comparer l’attente, le premier texte, la mémoire et le taux d’erreur.

## 1.2.0

- Dictionnaire personnel avec aperçu, remplacement littéral et priorité à l’expression la plus longue.
- Options de vocabulaire technique, de suppression des hésitations et de typographie française.
- Comparaison locale des modèles installés sur un même extrait. Temps médian, mémoire, transcription et taux d’erreur par mot avec référence.
- Écrans WPF bilingues Dictionnaire et Comparer. Tests intégrés des corrections et de la distance d’édition.

## 1.1.1

- Parakeet Ultra via Sherpa-ONNX sur CPU, en reconnaissance multilingue automatique.
- Import d’un dossier ou téléchargement de quatre fichiers ONNX INT8 et de vocabulaire avec contrôle SHA-256. Traitement par fenêtres pour les enregistrements longs.
- Ajout des licences et vérification de l’import, de la parole, du silence et du découpage.

Cette étape a donné lieu à un installateur local. Son code a été intégré dans le même instantané Git que la 1.2.0.

## 1.1.0

- Assistant de départ, thèmes, cartes de modèles et capsule de dictée animée avec niveau sonore, annulation et sons facultatifs.
- Comparaison CPU et périphériques Vulkan, préchargement, mesure de mémoire et suivi des microphones.
- Limite de dictée portée à une heure avec segmentation en mémoire.

## 1.0.1

- Meilleure vérification de la cible d’insertion et conservation des dictées récupérées en mémoire jusqu’à effacement.
- Réinitialisation du moteur après erreur, tests d’interface isolés et version de l’installateur pilotée par le projet.

## 1.0.0

- Première version Windows 11 x64 en .NET 10 et WPF. Capture NAudio, Silero VAD et Whisper via whisper.cpp sur CPU ou Vulkan.
- Raccourcis globaux, maintien ou bascule, insertion Unicode ou collage, historique facultatif et gestion des modèles.
- Installateur et désinstalleur NSIS par utilisateur avec Tiny fourni.
