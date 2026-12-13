# HandsFree 1.3.0

Dictée locale en français et en anglais pour Windows 11 x64. Le logiciel est développé en C# avec .NET 10, WPF, NAudio, Silero VAD et whisper.cpp via Whisper.net.

Pour reprendre le développement, consulter la [passation](HANDOFF.md), l’[architecture](ARCHITECTURE.md), la [feuille de route](ROADMAP.md) et l’[historique des versions](CHANGELOG.md).

## Première utilisation

1. Lancer `dist\HandsFree-1.3.0-x64-setup.exe`. L’exécutable local est non signé. L’installation par utilisateur contient déjà Tiny et le moteur de transcription.
2. Ouvrir HandsFree depuis le menu Démarrer. Sur une première installation, sélectionner la langue et le micro, puis choisir **Tester et commencer** ou **Commencer sans test**. Une mise à niveau conserve les préférences et peut relancer le test sur un extrait fourni, sans activer le micro.
3. Placer le curseur dans le Bloc-notes. Maintenir **Ctrl + Alt + Espace**, parler, puis relâcher les touches. Garder le même champ actif jusqu’à l’insertion. **Échap** annule la dictée.
4. Ouvrir Réglages pour changer de micro, régler le thème ou choisir le mode bascule. Avec Whisper, on peut aussi imposer le français ou l’anglais. En mode bascule, un appui lance la dictée et le suivant l’arrête. Pour changer le raccourci, saisir par exemple `Ctrl+Shift+F9` puis valider.
5. Fermer la fenêtre réduit HandsFree dans la zone de notification. Utiliser **Quitter** avant une mise à jour ou une désinstallation.

## Transcription en temps réel (1.3.0)

Dans **Réglages → Temps réel**, cocher **Transcrire pendant que je parle**. L’option est désactivée par défaut. La dictée est alors découpée aux pauses et traitée au fur et à mesure. Après le relâchement, il ne reste que la fin à transcrire. Le gain concerne les dictées de plus de 8 secondes environ. Une dictée plus courte demande toujours une transcription complète.

**Afficher le texte dans la capsule** montre le texte pendant la dictée. Le blanc est déjà transcrit, le vert peut encore changer. Les corrections du dictionnaire s’appliquent seulement au texte final. Quand cet affichage est actif, Windows masque la capsule dans les captures et les partages d’écran. Sur un moteur lent, la partie provisoire n’est pas calculée et le texte apparaît par blocs.

Le champ reçoit le texte une seule fois, à la fin. Si le moteur échoue pendant la dictée, l’audio restant est traité après l’arrêt, comme sans l’option. Avec la langue automatique de Whisper, la langue reconnue dans le premier passage est conservée jusqu’à la fin de la dictée. Cette option sollicite davantage le processeur ou la carte graphique, surtout avec l’affichage du texte.

## Dictionnaire et corrections

Dans **Dictionnaire**, saisir seulement le mot ou le nom attendu, par exemple `MC Mindlab`, puis **Ajouter**. HandsFree compare la prononciation du texte reconnu avec ce mot, y compris les sigles épelés en français ou en anglais. « MC Main Lab » ou « aime si mind lab » deviennent ainsi « MC Mindlab ». Whisper reçoit aussi ces mots avant l’écoute, ce qui améliore la reconnaissance. Les mots de trois sons ou moins doivent être reconnus à l’identique. Un mot du dictionnaire peut remplacer un mot courant presque homophone : vérifier les noms courts dans **Aperçu local**.

Si une même erreur revient toujours, remplir aussi **Entendu comme**, par exemple `next co` pour `Nexko`. Ce remplacement exact est prioritaire. La liste permet de modifier et de retirer chaque entrée. Tester la phrase dans **Aperçu local**. Les corrections s’appliquent après reconnaissance, avant l’insertion et l’historique. Elles fonctionnent avec Whisper et Parakeet. La casse du texte reconnu est ignorée. La correspondance la plus longue est prioritaire et une règle personnelle remplace la règle technique identique. Le texte de remplacement est littéral.

Trois options indépendantes sont désactivées par défaut. Le vocabulaire technique rétablit par exemple GitHub, TypeScript ou C#. Le nettoyage retire les hésitations isolées comme « euh » et « um ». La typographie française ajuste l’espace des guillemets et des signes doubles. Ces règles s’appliquent à toutes les langues quand elles sont activées. Désactiver le nettoyage pour la transcription mot à mot ou les commandes contenant de la ponctuation. Les règles sont stockées en clair avec les préférences locales dans `config.json`.

## Comparer les modèles

**Comparer** teste chaque modèle installé sur CPU et, pour Whisper, sur le GPU Vulkan disponible sélectionné. Le test utilise la détection automatique de langue et le texte brut. Il ne modifie ni le modèle actif ni le dictionnaire. Utiliser l’extrait anglais fourni ou choisir un WAV PCM mono 16 bits à 16 kHz, de 1 à 30 secondes. Pour mesurer la précision, saisir la transcription attendue.

Chaque ligne indique la médiane de trois passages après préchauffage, hors chargement du modèle. Développer une ligne pour voir la transcription. La mémoire affichée est celle du processus de calcul. Le taux d’erreur par mot est le nombre de substitutions, suppressions et insertions divisé par le nombre de mots de référence. La casse et la ponctuation sont ignorées. Le taux peut dépasser 100 %. Sans référence, un tiret est affiché. Comparer plusieurs extraits représentatifs avant de choisir un modèle. Les résultats restent en mémoire jusqu’au changement d’écran.

### Accélération de Parakeet

Le test de Sherpa-ONNX 1.13.8 livré avec HandsFree sur Windows x64 a renvoyé uniquement `CPUExecutionProvider` à la demande de CUDA. L’activation de CUDA nécessiterait une distribution différente du moteur et un nouveau test de compatibilité INT8. L’application garde Parakeet sur CPU et réserve Vulkan à Whisper.

## Choisir un modèle

| Profil | Modèle | Taille indicative |
| --- | --- | ---: |
| Rapide | Tiny inclus | 75 Mio |
| Équilibré | Small | 466 Mio |
| Ultra | Large V3 | 2,9 Gio |
| Turbo | Large V3 Turbo | 1,5 Gio |
| Parakeet Ultra | Moondream ONNX INT8 | 640 Mio |

### Parakeet Ultra

Dans **Modèles → Parakeet Ultra**, choisir **Télécharger** ou **Importer** et sélectionner le dossier `dist\models\parakeet-ultra`. Le dossier doit contenir `encoder.int8.onnx`, `decoder.int8.onnx`, `joiner.int8.onnx` et `tokens.txt` de la [conversion INT8 par leogaudin](https://huggingface.co/leogaudin/sherpa-onnx-nemo-parakeet-ultra-int8/tree/f7bc472677ff70be95cdb0ef9df509fee6f5ec0b). Les quatre fichiers sont vérifiés par SHA-256 avant activation. Le fichier SafeTensors de [Moondream](https://huggingface.co/moondream/parakeet-ultra) ne peut pas être importé directement.

Sherpa-ONNX utilise le CPU avec reconnaissance multilingue automatique. Les réglages de langue et de GPU s’appliquent à nouveau en revenant à Whisper. Les dictées longues sont traitées par fenêtres de 20 à 30 secondes, avec une coupure au point de faible énergie le plus proche quand c’est possible. Voir les [attributions](THIRD-PARTY.md).

### Whisper

Dans Modèles, télécharger ou importer le fichier correspondant depuis le [catalogue GGML](https://huggingface.co/ggerganov/whisper.cpp/tree/main). Choisir les modèles multilingues sans suffixe .en. HandsFree vérifie leur empreinte SHA-256. Un téléchargement interrompu peut reprendre si le serveur le permet. Tiny reste disponible même après suppression des autres modèles.

La livraison locale contient aussi `dist\models\ggml-small.bin` et `dist\models\ggml-large-v3.bin`. Utiliser **Importer** sur la ligne correspondante. L’import crée une copie dans le profil Windows. Ces fichiers supplémentaires ne sont pas téléchargés par le script de compilation.

Le test compare le CPU à chaque GPU visible par le moteur Vulkan sur le modèle actif. Après un premier passage, HandsFree chronomètre la deuxième transcription. Le mode Auto privilégie le temps le plus court. Les chiffres indiquent la RAM résidente et, si les compteurs Windows sont disponibles, la mémoire graphique dédiée du processus pendant le test. La VRAM totale du matériel est une estimation issue du registre. La recommandation tient également compte du nombre de processeurs logiques, de la RAM et de la mémoire graphique déclarée. Sans carte graphique adaptée, elle propose Parakeet Ultra à partir de 8 Gio de RAM et de 4 processeurs logiques. Ce modèle occupe environ 1,2 à 1,5 Gio de RAM pendant son utilisation. Un pilote Vulkan fonctionnel est nécessaire à l’accélération. En cas d’échec GPU, l’application continue sur CPU jusqu’au prochain démarrage, test ou changement du réglage Calcul. Le premier chargement peut être plus lent que le temps affiché.

## Confidentialité

L’audio reste en mémoire. La transcription fonctionne hors ligne. Seul un téléchargement de modèle demandé par l’utilisateur nécessite Internet. L’historique est désactivé par défaut. Activé, il conserve les 100 dernières dictées en clair dans `%LOCALAPPDATA%\HandsFree\history.json`. Le désactiver ne supprime pas les anciennes entrées. Le bouton **Effacer l’historique** les retire. Les préférences et les modèles téléchargés se trouvent dans le même dossier.

La dictée s’arrête au bout d’une heure. Sans l’option temps réel, le moteur traite des segments d’au plus 150 secondes, coupés à une pause après deux minutes. Avec elle, les segments durent de 8 à 28 secondes. Sans pause, la coupe se fait au moment le plus calme et peut affecter un mot. L’audio non compressé occupe environ 110 Mio par heure avant le traitement. Un changement de fenêtre bloque l’insertion et rend le texte récupérable dans HandsFree. Les champs ayant des identifiants Windows distincts sont également vérifiés. Plusieurs champs web peuvent partager le même identifiant. Le texte récupéré reste en mémoire jusqu’à son effacement manuel ou la fermeture du logiciel. Les applications lancées en administrateur peuvent refuser la saisie. **Réglages → Écriture du texte** propose trois modes. **Progressive** vise 0,4 seconde au maximum : un texte court est tapé, un texte de plus de 120 caractères est tapé au début puis collé. **Collage direct** colle tout. **Frappe seule** n’utilise jamais le presse-papiers et sa durée dépend de la longueur et de l’application. Le collage par Ctrl+V utilise temporairement le presse-papiers Windows. Choisir **Frappe seule** pour les applications qui n’acceptent pas Ctrl+V, comme certains terminaux. Des gestionnaires tiers peuvent lire son contenu et la restauration des formats complexes peut échouer. La confidentialité du texte inséré dépend ensuite de l’application destinataire.

Pour désinstaller, ouvrir **Paramètres Windows → Applications → Applications installées → HandsFree**. Les modèles téléchargés, les préférences et l’historique ont chacun une case de suppression indépendante.

## Nouveautés de la 1.1.0

Dans **Réglages**, choisir le thème Windows, clair ou sombre. La capsule affiche le niveau réel du micro, le temps écoulé et une croix pour annuler. Elle se place en haut, au centre ou en bas de l’écran principal. Les sons de début et de fin sont facultatifs. Les animations respectent les préférences de Windows.

Le mode mémoire automatique précharge le modèle et libère le moteur après cinq minutes sans utilisation. Le mode économie ne précharge rien. Si un micro sélectionné disparaît, vérifier la liste dans Réglages. Deux périphériques portant le même nom peuvent être confondus.

Pour passer à la 1.3.0, quitter HandsFree depuis la zone de notification puis lancer directement le nouvel installateur. Pour relancer la comparaison, choisir **Tester CPU et GPU**.

## Développement

Prérequis de compilation sous Windows x64 : SDK .NET 10 et Build Tools Visual Studio 2022 avec les fichiers redistribuables Visual C++ x64. Exécuter `.\build.ps1` dans PowerShell depuis la racine du dépôt. Le script restaure les dépendances, vérifie les téléchargements, teste le moteur et génère l’installateur NSIS autonome.

Sur un compte sans installation existante, `.\smoke.ps1` vérifie installation, mise à niveau, transcription CPU, silence, interface bilingue, raccourci et désinstallation. Le test modifie temporairement le menu Démarrer et l’inscription aux applications Windows.

Pour tester aussi le comparateur avec les modèles déjà installés, définir `$env:HF_COMPARE_TEST='1'` avant la compilation. Ce test peut durer plusieurs minutes.

Tests complémentaires en session déverrouillée

```powershell
.\.cache\release\HandsFree.exe --test-insertion | Out-Host
.\.cache\release\HandsFree.exe --test gpu | Out-Host
```

Sélectionner le champ de test pour vérifier la saisie Unicode. Pour un essai réel, utiliser le Bloc-notes, puis vérifier les deux modes, l’annulation et le changement de fenêtre. Voir aussi [l’architecture](README.md#architecture) et les [licences tierces](THIRD-PARTY.md).
