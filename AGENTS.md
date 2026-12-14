# Instructions de développement — HandsFree

HandsFree est une application de dictée locale pour Windows 11 x64, éditée par Nexko sous licence MIT. Le contrat utilisateur est simple. Depuis un champ de texte, parler avec un raccourci global, relâcher et obtenir une insertion unique. La dictée doit fonctionner hors ligne sur CPU.

## Avant de modifier

- Lire `git status -sb`, `git log -3 --oneline` et le diff concernant la tâche. Préserver les travaux locaux et les données de l’utilisateur. Vérifier la version dans [HandsFree.csproj](src/HandsFree.csproj).
- Pour une reprise, consulter [HANDOFF.md](docs/HANDOFF.md). Le [plan](docs/ROADMAP.md) distingue les fonctionnalités livrées des pistes futures. Le [journal](CHANGELOG.md) donne les changements par version.
- Respecter les consignes de la demande en cours. Un accord de publication donné pour une version antérieure ne s’étend pas aux suivantes.

## Invariants

- C# et .NET 10, WPF, PowerShell et NSIS. Réutiliser les composants et les dépendances existants. Éviter les réécritures sans bénéfice mesurable.
- Conserver l’audio et les hypothèses provisoires en mémoire. Aucun envoi de contenu dicté, aucune télémétrie, aucun texte dicté dans les logs. Historique local désactivé par défaut. Ne pas lire les données personnelles pour les tests.
- Les téléchargements de modèles sont déclenchés par l’utilisateur. Vérifier les empreintes avant activation. Garder Whisper Tiny utilisable hors ligne, l’isolation du moteur et le repli GPU vers CPU.
- Garder le fil WPF disponible. Respecter l’annulation, la perte de focus, la récupération du texte et la confidentialité du presse-papiers. Ne jamais insérer une hypothèse intermédiaire dans l’application cible.
- Préserver les configurations existantes, les modèles installés et l’ordre des cinq premiers modèles, lus par indice dans les configurations antérieures à la 1.4.0. Maintenir les interfaces française et anglaise, les thèmes clair, sombre et système, le clavier et la réduction des animations.
- Utiliser la compétence `ui-ux-pro-max` pour les interfaces quand elle est disponible. Cibler WPF. Employer les styles communs de [Buttons.xaml](src/Buttons.xaml) et les éléments de [Theme.cs](src/Theme.cs). Conserver la direction validée : noir et blanc, un seul trait de 2,5 pixels, rouge seulement pendant l’écoute.

## Vérification et livraison

Depuis la racine dans PowerShell, avec le SDK .NET 10 et les composants C++ x64 de Visual Studio 2022 disponibles, exécuter la commande suivante.

```powershell
.\build.ps1
```

Le script télécharge les ressources de compilation manquantes, vérifie les empreintes, restaure NuGet en mode verrouillé, recrée `.cache\release`, teste et produit le paquet autonome dans `dist`. Il ne lance pas l’installation. Pour une itération après cette préparation :

```powershell
dotnet build src --no-restore -o .cache/dev
if ($LASTEXITCODE) { throw 'Build' }
$app = '.\.cache\dev\HandsFree.exe'
& $app --test cpu | Out-Host
if ($LASTEXITCODE) { throw 'CPU' }
& $app --test-ui | Out-Host
if ($LASTEXITCODE) { throw 'WPF' }
```

- Ajouter un test ciblé pour chaque nouvelle logique. Consulter [HANDOFF.md](docs/HANDOFF.md) pour les tests facultatifs, les prérequis matériels et les limites. Vérifier le code de sortie après chaque commande native. Les tests intégrés sont pilotés par l’exécutable.
- Ne pas lancer `scripts\smoke.ps1` sur le profil qui utilise HandsFree. Il installe et désinstalle réellement le produit. Utiliser un compte Windows vierge ou une VM de test.
- Pour chaque version, aligner le projet, les deux README et le journal. Préparer l’installateur local avec `build.ps1`. Revoir `git diff --check` et le contenu indexé avant tout commit.
- Exclure les binaires, les modèles, les fichiers audio, les profils et les secrets du dépôt. Ne pas modifier l’installation utilisée ni effectuer de push ou de publication externe sans demande explicite.
