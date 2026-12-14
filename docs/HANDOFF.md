# Reprendre HandsFree

**Point de départ — 1.8.0 sur Windows 11 x64.** L’interface suit la direction « Un seul trait » validée par le propriétaire : noir et blanc, un trait de 2,5 pixels, rouge réservé à l’écoute. Commencer par la [feuille de route](ROADMAP.md) et le [flux audio](ARCHITECTURE.md). Le [README français](../README.fr.md) décrit le produit côté utilisateur.

## Première session

1. Ouvrir le dépôt local existant. Vérifier `git status -sb`, `git log -5 --oneline --decorate` et la version de [HandsFree.csproj](../src/HandsFree.csproj). Les fichiers locaux non suivis peuvent être précieux. Ne pas réinitialiser le dépôt.
2. Lire les consignes communes de [AGENTS.md](../AGENTS.md). Examiner `Start`, `Stop` et `Complete` dans [Dictation.cs](../src/Dictation.cs), puis `Capture.Add`, `Capture.Finish`, `Engine.Run`, `Engine.Worker` et `Desktop.Insert`.
3. Présenter une proposition de découpage et un protocole de mesure avant de modifier le moteur. Le modèle de texte local et la distribution publique sont des étapes ultérieures.

## Décisions à conserver

- Le choix validé est C# avec .NET 10 et WPF pour Windows 11 x64. Les premières pistes Rust et Tauri ont été abandonnées. Le référentiel est indépendant de Handy.
- La 1.2.0 comprend les ajouts de la 1.1.1. Ne pas chercher de commit 1.1.1 distinct. Les modèles et exécutables sont exclus du dépôt. Un nouveau clone nécessite la préparation des ressources via [build.ps1](../build.ps1).
- La dictée ne dépend d’aucun serveur. Le dictionnaire fonctionne par règles littérales après reconnaissance. Les essais de comparaison utilisent le texte brut. L’historique est facultatif.
- Le logo a été redessiné en vectoriel d’après l’aperçu du propriétaire. La source est [logo.svg](../assets/logo.svg), le dessin de l’application est dans [Logo.cs](../src/Logo.cs). `logo.ico` et `setup.bmp` en dérivent. Pour les écrans, utiliser `ui-ux-pro-max` avec la cible WPF. Sur la machine de développement, chercher son fichier dans `$HOME\.claude\skills\ui-ux-pro-max\SKILL.md` ou `$HOME\.agents\skills\ui-ux-pro-max\SKILL.md`. Python peut être disponible dans `$HOME\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe` même si la commande python est absente.
- Les paquets sont locaux et non signés. Les sources, les tags, les installateurs et les publications GitHub Releases sont des livrables distincts. Aucune automatisation distante n’est requise pour compiler.

## Base de mesure

La machine de validation dispose de 32 Gio de RAM, de 28 processeurs logiques et d’une RTX 5070 avec 12 Gio de VRAM. Sur l’extrait anglais fourni d’environ 11 secondes, le comparateur 1.2.0 a mesuré les médianes suivantes après préchauffage.

| Modèle | CPU | Vulkan |
| --- | ---: | ---: |
| Whisper Tiny | 495 ms | 115 ms |
| Whisper Large V3 | 19 839 ms | 644 ms |
| Whisper Large V3 Turbo | 17 246 ms | 401 ms |
| Parakeet Ultra INT8 | 458 ms | indisponible |

Ces sept essais ont obtenu 0 % d’erreur par mot sur cet extrait court. Il ne suffit pas à classer la précision. Small était disponible dans les fichiers de distribution et a été testé séparément en français. Ces chiffres sont des observations locales, sans garantie sur d’autres PC.

L’ancien Parakeet Ultra ONNX reste sur CPU. Sa version GGUF du catalogue utilise Vulkan.

### Modèles du catalogue (1.4.0)

Sur la même machine, 37 modèles sur 75 ont été essayés, dont les 31 mis en avant, avec des phrases lues des corpus publics et un bruit de fond de 15 secondes. Aucun échec, aucun texte inventé sur le bruit. Pour les 38 autres, seuls le lien, la taille et l’empreinte publiée ont été contrôlés. Temps pour une phrase française de 10 secondes, modèle chargé :

| Modèle | Vulkan | CPU | Mémoire graphique |
| --- | ---: | ---: | ---: |
| Cohere Transcribe 2 Nano | 98 ms | 395 ms | 548 Mio |
| Parakeet Ultra | 125 ms | 430 ms | 745 Mio |
| Cohere Transcribe 2 | 158 ms | 1 397 ms | 2 302 Mio |
| Whisper Large v3 Turbo | 235 ms | 5 796 ms | 978 Mio |
| Qwen3-ASR 1.7B | 357 ms | 2 422 ms | 2 376 Mio |
| Whisper Large v3 | 361 ms | 8 064 ms | 1 997 Mio |
| Voxtral Mini 3B | 521 ms | non mesuré | 5 392 Mio |

En continu, Nemotron Streaming 3.5 rend le texte final 40 ms après la fin d’une dictée de 51 secondes, avec 1,5 % d’erreurs par mot. Le premier chargement d’un modèle sur la carte graphique a pris de 2 à 14 secondes en général, et jusqu’à 44 secondes pour les plus lourds pendant que des téléchargements occupaient le disque.

```powershell
& $app --try-model C:\chemin\modele.gguf gpu fr extrait.wav | Out-Host
```

### Transcription en temps réel (1.3.0)

Attente entre le relâchement et le texte final, hors insertion, sur un extrait français de 51 secondes en voix de synthèse rejoué en temps réel. Langue automatique, modèle préchauffé.

| Modèle | Option désactivée | Temps réel et texte affiché | Erreur par mot |
| --- | ---: | ---: | ---: |
| Whisper Small, Vulkan | 749 ms | 180 ms | 0,7 % puis 0,7 % |
| Whisper Turbo, Vulkan | 910 ms | 286 ms | 0,7 % puis 0,7 % |
| Parakeet Ultra, CPU | 2 523 ms | 223 ms | 0,7 % puis 0,7 % |
| Whisper Small, CPU | 7 095 ms | 1 736 ms | 0,7 % puis 0,7 % |

Small sur CPU a été mesuré pendant d’autres calculs. Une dictée de 6 secondes ne gagne rien. Sans pause dans la parole, le gain est plus faible. Ces mesures ne remplacent pas des essais au micro.

```powershell
& $app --bench-live "$PWD\dist\models\ggml-small.bin" gpu extrait.wav reference.txt | Out-Host
```

## Tests utiles

Après `.\build.ps1`, lancer les commandes pertinentes depuis la racine. Dans PowerShell, le pipeline vers `Out-Host` permet d’attendre la fin de l’exécutable graphique. Vérifier `$LASTEXITCODE` après chaque appel.

```powershell
$app = '.\.cache\release\HandsFree.exe'
& $app --test cpu | Out-Host
& $app --test-ui | Out-Host
& $app --adapters | Out-Host
& $app --test gpu | Out-Host
& $app --test-parakeet "$PWD\dist\models\parakeet-ultra" | Out-Host
```

- Le test GPU suppose un pilote Vulkan compatible. Le dernier test nécessite le dossier local du modèle. Il vérifie l’import incomplet, la reconnaissance, le silence et un extrait répété. Le script de compilation le lance automatiquement quand le dossier est présent.
- Pour rejouer la comparaison de tous les modèles installés, définir `$env:HF_COMPARE_TEST='1'` avant `--test-ui`, puis retirer cette variable de la session. `HF_BENCHMARK_TEST` déclenche le test matériel du modèle de test. Les deux opérations peuvent être longues.
- Le test WPF crée des options de test et utilise un raccourci différent de celui de l’application normale. Il couvre aussi le découpage sur signal synthétique, les corrections et le calcul des erreurs. Il ne prouve pas la bonne capture du microphone ni l’insertion dans un éditeur externe.
- `--test-ui` affiche aussi le temps de démarrage et la mémoire de la fenêtre, de 0,5 à 1 seconde et 135 Mio sur la machine de validation. Il contrôle la reprise d’un téléchargement coupé avec un serveur simulé, puis la pause, la reprise et l’annulation dans la file.
- `--test-insertion` requiert un bureau déverrouillé et le focus dans sa fenêtre de test. Le bureau automatisé a déjà échoué à fournir ce focus. Ne pas contourner le contrôle de cible. Tester ensuite manuellement dans le Bloc-notes, un navigateur et un éditeur de code avec un texte non sensible.
- Le cycle complet de la 1.8.0 a été testé sur une copie isolée de la même machine, avec son propre dossier et ses propres clés : installation par la fenêtre, fichier verrouillé, réinstallation sur une application ouverte, mise à jour silencieuse, désinstallation annulée puis effectuée. La première dictée a été essayée avec une voix de synthèse injectée à la place du micro. Restent à valider un PC vierge et un vrai micro. Le script [smoke.ps1](../scripts/smoke.ps1) refuse une installation existante.

## Publier une version

L’application lit la dernière release de `Nexkoo/HandsFree` sans identifiant. Le dépôt doit donc être public, ou l’adresse dans [Updates.cs](../src/Updates.cs) doit viser un dépôt public. Le tag suit la forme `v1.7.1` et l’installateur joint garde son nom, `HandsFree-1.7.1-x64-setup.exe`. GitHub calcule l’empreinte que l’application exige. Une release sans cet installateur est refusée. La confiance repose sur le compte GitHub, car l’installateur n’est pas signé.

Joindre aussi `dist\HandsFree-Setup.exe`, le même installateur sous un nom fixe. Les liens de téléchargement des README visent ce nom, la mise à jour automatique vise l’autre. GitHub compte ainsi séparément les nouveaux téléchargements et les mises à jour. `.\scripts\stats.ps1` affiche les deux. Ce sont des téléchargements, pas des personnes, et supprimer une release efface ses chiffres.

```powershell
gh release create v1.8.0 dist\HandsFree-Setup.exe dist\HandsFree-1.8.0-x64-setup.exe --title "HandsFree 1.8.0" --notes-file notes.md
```

Le parcours complet a été essayé sur une copie isolée, de la 9.0.0 à la 9.0.1 avec un serveur local : fenêtre ouverte, application masquée et fichiers verrouillés. Il reste à le valider avec une vraie release.

## Risques à surveiller

La découpe en temps réel a été validée sur des voix de synthèse. Vérifier au micro la parole sans pause, les fins de mots et la ponctuation aux jointures. Le mode d’écriture progressif colle la fin des textes longs : une application qui ignore Ctrl+V ne reçoit que le début. Une durée d’écriture longue allonge la frappe, jusqu’à 3 secondes. Une perte de focus ou Échap pendant la frappe peut laisser un début de texte dans la cible, le texte complet restant récupérable.

Les flux binaires du worker n’acceptent qu’un échange à la fois. Ne pas lancer plusieurs appels simultanés sur une instance. Tester le retard d’un ancien résultat après annulation, la perte du processus GPU et le changement de cible. Des champs web différents peuvent avoir le même identifiant natif. Le collage facultatif ne garantit pas la restauration de tous les formats du presse-papiers.

## Prompt de reprise

> Reprends HandsFree 1.8.0 en suivant CLAUDE.md et AGENTS.md. Lis HANDOFF.md, ARCHITECTURE.md et ROADMAP.md, puis vérifie le code et Git. Propose un plan pour l’étape suivante de la feuille de route. Préserve l’insertion finale unique et les données de l’utilisateur. Utilise ui-ux-pro-max pour WPF. Pour cette première étape, présente ton plan et attends ma validation avant de coder.
