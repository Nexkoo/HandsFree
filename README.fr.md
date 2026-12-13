# HandsFree 1.1.0

Dictée locale en français et en anglais pour Windows 11 x64. Le logiciel est développé en C# avec .NET 10, WPF, NAudio, Silero VAD et whisper.cpp via Whisper.net.

## Première utilisation

1. Lancer `dist\HandsFree-1.1.0-x64-setup.exe`. L’exécutable local est non signé. L’installation par utilisateur contient déjà Tiny et le moteur de transcription.
2. Ouvrir HandsFree depuis le menu Démarrer. Sur une première installation, sélectionner la langue et le micro, puis choisir **Tester et commencer** ou **Commencer sans test**. Une mise à niveau conserve les préférences et peut relancer le test sur un extrait fourni, sans activer le micro.
3. Placer le curseur dans le Bloc-notes. Maintenir **Ctrl + Alt + Espace**, parler, puis relâcher les touches. Garder le même champ actif jusqu’à l’insertion. **Échap** annule la dictée.
4. Ouvrir Réglages pour changer de micro, imposer le français ou l’anglais, régler le thème ou choisir le mode bascule. En mode bascule, un appui lance la dictée et le suivant l’arrête. Pour changer le raccourci, saisir par exemple `Ctrl+Shift+F9` puis valider.
5. Fermer la fenêtre réduit HandsFree dans la zone de notification. Utiliser **Quitter** avant une mise à jour ou une désinstallation.

## Choisir un modèle

| Profil | Modèle | Taille indicative |
| --- | --- | ---: |
| Rapide | Tiny inclus | 75 Mio |
| Équilibré | Small | 466 Mio |
| Ultra | Large V3 | 2,9 Gio |
| Turbo | Large V3 Turbo | 1,5 Gio |

Dans Modèles, télécharger ou importer le fichier correspondant depuis le [catalogue GGML](https://huggingface.co/ggerganov/whisper.cpp/tree/main). Choisir les modèles multilingues sans suffixe .en. HandsFree vérifie leur empreinte SHA-256. Un téléchargement interrompu peut reprendre si le serveur le permet. Tiny reste disponible même après suppression des autres modèles.

La livraison locale contient aussi `dist\models\ggml-small.bin` et `dist\models\ggml-large-v3.bin`. Utiliser **Importer** sur la ligne correspondante. L’import crée une copie dans le profil Windows. Ces fichiers supplémentaires ne sont pas téléchargés par le script de compilation.

Le test compare le CPU à chaque GPU visible par le moteur Vulkan sur le modèle actif. Après un premier passage, HandsFree chronomètre la deuxième transcription. Le mode Auto privilégie le temps le plus court. Les chiffres indiquent la RAM résidente et, si les compteurs Windows sont disponibles, la mémoire graphique dédiée du processus pendant le test. La VRAM totale du matériel est une estimation issue du registre. La recommandation tient également compte du nombre de processeurs logiques, de la RAM et de la mémoire graphique déclarée. Un pilote Vulkan fonctionnel est nécessaire à l’accélération. En cas d’échec GPU, l’application réessaie sur CPU. Le premier chargement peut être plus lent que le temps affiché.

## Confidentialité

L’audio reste en mémoire. La transcription fonctionne hors ligne. Seul un téléchargement de modèle demandé par l’utilisateur nécessite Internet. L’historique est désactivé par défaut. Activé, il conserve les 100 dernières dictées en clair dans `%LOCALAPPDATA%\HandsFree\history.json`. Le désactiver ne supprime pas les anciennes entrées. Le bouton **Effacer l’historique** les retire. Les préférences et les modèles téléchargés se trouvent dans le même dossier.

La dictée s’arrête au bout d’une heure. Le moteur traite des segments d’environ deux minutes, en privilégiant une pause et en coupant au plus tard après 150 secondes. Une coupure en pleine phrase peut affecter la transcription. L’audio non compressé occupe environ 110 Mio par heure avant le traitement. Un changement de fenêtre bloque l’insertion et rend le texte récupérable dans HandsFree. Les champs ayant des identifiants Windows distincts sont également vérifiés. Plusieurs champs web peuvent partager le même identifiant. Le texte récupéré reste en mémoire jusqu’à son effacement manuel ou la fermeture du logiciel. Les applications lancées en administrateur peuvent refuser la saisie. Le collage facultatif par Ctrl+V utilise temporairement le presse-papiers Windows. Des gestionnaires tiers peuvent lire son contenu et la restauration des formats complexes peut échouer. La confidentialité du texte inséré dépend ensuite de l’application destinataire.

Pour désinstaller, ouvrir **Paramètres Windows → Applications → Applications installées → HandsFree**. Les modèles téléchargés, les préférences et l’historique ont chacun une case de suppression indépendante.

## Nouveautés de la 1.1.0

Dans **Réglages**, choisir le thème Windows, clair ou sombre. La capsule affiche le niveau réel du micro, le temps écoulé et une croix pour annuler. Elle se place en haut, au centre ou en bas de l’écran principal. Les sons de début et de fin sont facultatifs. Les animations respectent les préférences de Windows.

Le mode mémoire automatique précharge le modèle et libère le moteur après cinq minutes sans utilisation. Le mode économie ne précharge rien. Si un micro sélectionné disparaît, vérifier la liste dans Réglages. Deux périphériques portant le même nom peuvent être confondus.

Pour passer de 1.0.0 ou 1.0.1 à 1.1.0, quitter HandsFree depuis la zone de notification puis lancer directement le nouvel installateur. Pour relancer la comparaison, choisir **Tester CPU et GPU**.

## Développement

Prérequis de compilation sous Windows x64 : SDK .NET 10 et Build Tools Visual Studio 2022 avec les fichiers redistribuables Visual C++ x64. Exécuter `.\build.ps1` dans PowerShell depuis la racine du dépôt. Le script restaure les dépendances, vérifie les téléchargements, teste le moteur et génère l’installateur NSIS autonome.

Sur un compte sans installation existante, `.\smoke.ps1` vérifie installation, mise à niveau, transcription CPU, silence, interface bilingue, raccourci et désinstallation. Le test modifie temporairement le menu Démarrer et l’inscription aux applications Windows.

Tests complémentaires en session déverrouillée

```powershell
.\.cache\release\HandsFree.exe --test-insertion | Out-Host
.\.cache\release\HandsFree.exe --test gpu | Out-Host
```

Sélectionner le champ de test pour vérifier la saisie Unicode. Pour un essai réel, utiliser le Bloc-notes, puis vérifier les deux modes, l’annulation et le changement de fenêtre. Voir aussi [l’architecture](README.md#architecture) et les [licences tierces](THIRD-PARTY.md).
