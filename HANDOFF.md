# Reprendre HandsFree

**Point de départ — 1.2.0 sur Windows 11 x64.** La prochaine étape proposée est la transcription progressive. Commencer par le [plan 1.3.0](ROADMAP.md) et le [flux audio](ARCHITECTURE.md). Le [README français](README.fr.md) décrit le produit côté utilisateur.

## Première session

1. Ouvrir le dépôt local existant. Vérifier `git status -sb`, `git log -5 --oneline --decorate` et la version de [HandsFree.csproj](HandsFree.csproj). Les fichiers locaux non suivis peuvent être précieux. Ne pas réinitialiser le dépôt.
2. Lire les consignes communes de [AGENTS.md](AGENTS.md). Examiner `Start`, `Stop` et `Complete` dans [Dictation.cs](Dictation.cs), puis `Capture.Add`, `Capture.Finish`, `Engine.Run`, `Engine.Worker` et `Desktop.Insert`.
3. Présenter une proposition de découpage et un protocole de mesure avant de modifier le moteur. Le modèle de texte local et la distribution publique sont des étapes ultérieures.

## Décisions à conserver

- Le choix validé est C# avec .NET 10 et WPF pour Windows 11 x64. Les premières pistes Rust et Tauri ont été abandonnées. Le référentiel est indépendant de Handy.
- La 1.2.0 comprend les ajouts de la 1.1.1. Ne pas chercher de commit 1.1.1 distinct. Les modèles et exécutables sont exclus du dépôt. Un nouveau clone nécessite la préparation des ressources via [build.ps1](build.ps1).
- La dictée ne dépend d’aucun serveur. Le dictionnaire fonctionne par règles littérales après reconnaissance. Les essais de comparaison utilisent le texte brut. L’historique est facultatif.
- Le logo définitif doit encore être fourni. Conserver l’identité provisoire. Pour les écrans, utiliser `ui-ux-pro-max` avec la cible WPF. Sur la machine de développement, chercher son fichier dans `$HOME\.claude\skills\ui-ux-pro-max\SKILL.md` ou `$HOME\.agents\skills\ui-ux-pro-max\SKILL.md`. Python peut être disponible dans `$HOME\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe` même si la commande python est absente.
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

La sonde CUDA de Sherpa-ONNX 1.13.8 a annoncé uniquement `CPUExecutionProvider` et un repli CPU. Garder Parakeet Ultra sur CPU pour cette distribution. Son import attend les quatre fichiers ONNX INT8 et de vocabulaire décrits dans le README. Les poids SafeTensors originaux ne sont pas directement chargeables.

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
- `--test-insertion` requiert un bureau déverrouillé et le focus dans sa fenêtre de test. Le bureau automatisé a déjà échoué à fournir ce focus. Ne pas contourner le contrôle de cible. Tester ensuite manuellement dans le Bloc-notes, un navigateur et un éditeur de code avec un texte non sensible.
- Le cycle NSIS a été testé sur la 1.0.0. La mise à niveau et la désinstallation de la 1.2.0 restent à valider sur un profil propre. Le script [smoke.ps1](smoke.ps1) refuse une installation existante.

## Risques à traiter en 1.3.0

Le niveau sonore est déjà animé en direct. Le texte arrive seulement après l’arrêt. Les segments de deux minutes limitent la taille d’une inférence mais restent en RAM jusqu’à la fin de la capture. Une découpe plus courte sans gestion des frontières risque de répéter ou de perdre des mots.

Les flux binaires du worker n’acceptent qu’un échange à la fois. Ne pas lancer plusieurs appels simultanés sur une instance. Tester le retard d’un ancien résultat après annulation, la perte du processus GPU et le changement de cible. Des champs web différents peuvent avoir le même identifiant natif. Le collage facultatif ne garantit pas la restauration de tous les formats du presse-papiers.

## Prompt de reprise

> Reprends HandsFree 1.2.0 en suivant CLAUDE.md et AGENTS.md. Lis HANDOFF.md, ARCHITECTURE.md et la section 1.3.0 de ROADMAP.md, puis vérifie le code et Git. Propose un plan pour la transcription progressive locale. Décris la concurrence, les frontières de segments, l’annulation, le repli CPU et les mesures avant/après. Préserve l’insertion finale unique et les données de l’utilisateur. Utilise ui-ux-pro-max pour WPF. Pour cette première étape, présente ton plan et attends ma validation avant de coder.
