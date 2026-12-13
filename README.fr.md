# HandsFree 1.0.1

Dictée locale en français et en anglais pour Windows 11 x64. Le logiciel est développé en C# avec .NET 10, WPF, NAudio, Silero VAD et whisper.cpp via Whisper.net.

## Première utilisation

1. Lancer `dist\HandsFree-1.0.1-x64-setup.exe`. L’exécutable local est non signé. L’installation par utilisateur contient déjà Tiny et le moteur de transcription.
2. Ouvrir HandsFree depuis le menu Démarrer. Le premier test compare le CPU et Vulkan sur un extrait vocal fourni. Il ne sollicite pas le micro.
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

Le choix automatique du calcul compare deux exécutions à chaud, une sur CPU et une sur Vulkan. La mémoire affichée est le pic du processus. La recommandation tient également compte du nombre de processeurs logiques, de la RAM et de la mémoire graphique déclarée. Un pilote Vulkan fonctionnel est nécessaire à l’accélération. En cas d’échec GPU, l’application réessaie sur CPU. Le premier chargement peut être plus lent que le temps affiché.

## Confidentialité

L’audio reste en mémoire. La transcription fonctionne hors ligne. Seul un téléchargement de modèle demandé par l’utilisateur nécessite Internet. L’historique est désactivé par défaut. Activé, il conserve les 100 dernières dictées en clair dans `%LOCALAPPDATA%\HandsFree\history.json`. Le désactiver ne supprime pas les anciennes entrées. Le bouton **Effacer l’historique** les retire. Les préférences et les modèles téléchargés se trouvent dans le même dossier.

La dictée s’arrête au bout de 15 minutes. Un changement de fenêtre bloque l’insertion et rend le texte récupérable dans HandsFree. Les champs ayant des identifiants Windows distincts sont également vérifiés. Plusieurs champs web peuvent partager le même identifiant. Le texte récupéré reste en mémoire jusqu’à son effacement manuel ou la fermeture du logiciel. Les applications lancées en administrateur peuvent refuser la saisie. Le collage facultatif par Ctrl+V utilise temporairement le presse-papiers Windows. Des gestionnaires tiers peuvent lire son contenu et la restauration des formats complexes peut échouer. La confidentialité du texte inséré dépend ensuite de l’application destinataire.

Pour désinstaller, ouvrir **Paramètres Windows → Applications → Applications installées → HandsFree**. Les modèles téléchargés, les préférences et l’historique ont chacun une case de suppression indépendante.

## Développement

Prérequis de compilation sous Windows x64 : SDK .NET 10 et Build Tools Visual Studio 2022 avec les fichiers redistribuables Visual C++ x64. Exécuter `.\build.ps1` dans PowerShell depuis la racine du dépôt. Le script restaure les dépendances, vérifie les téléchargements, teste le moteur et génère l’installateur NSIS autonome.

Sur un compte sans installation existante, `.\smoke.ps1` vérifie installation, mise à niveau, transcription CPU, silence, interface bilingue, raccourci et désinstallation. Le test modifie temporairement le menu Démarrer et l’inscription aux applications Windows.

Tests complémentaires en session déverrouillée

```powershell
.\.cache\release\HandsFree.exe --test-insertion | Out-Host
.\.cache\release\HandsFree.exe --test gpu | Out-Host
```

Sélectionner le champ de test pour vérifier la saisie Unicode. Pour un essai réel, utiliser le Bloc-notes, puis vérifier les deux modes, l’annulation et le changement de fenêtre. Voir aussi [l’architecture](README.md#architecture) et les [licences tierces](THIRD-PARTY.md).
