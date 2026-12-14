# Architecture de HandsFree 1.8.0

## Du raccourci au champ de texte

```mermaid
flowchart TD
    A[Raccourci Windows] --> B[Dictation.Start et cible active]
    B --> C[NAudio et Capture.Add]
    C --> D[Niveau sonore dans la capsule]
    C --> E[Segments PCM en mémoire]
    E -->|option temps réel| F[Live, un segment à la fois]
    E -->|après RecordingStopped| F
    F --> G[Engine.Run et processus enfant]
    G --> H[Silero VAD]
    H --> I[transcribe.cpp, CPU ou Vulkan]
    H --> J[Anciens moteurs Whisper.net et Sherpa-ONNX]
    I --> K[Assemblage puis Corrections.Apply]
    J --> K
    K --> L[Desktop.Insert]
    L --> M[Succès et historique facultatif]
    L --> N[Échec et texte récupérable]
```

Le projet [HandsFree.csproj](../src/HandsFree.csproj) génère un seul exécutable autonome Windows x64. Le mode de lancement détermine son rôle. [Engine.cs](../src/Engine.cs) contient le point d’entrée STA, le verrou d’instance de l’application, les commandes de test, la sonde Vulkan et le processus de transcription.

### Capture et durée de vie

1. [Desktop.cs](../src/Desktop.cs) enregistre le raccourci global. Le gestionnaire de messages de [Dictation.cs](../src/Dictation.cs) déclenche la dictée en maintien ou en bascule. `Start` mémorise la fenêtre active et le champ natif exposé par Windows. Échap est réservé pendant l’opération quand le système le permet.
2. NAudio fournit du PCM mono 16 bits à 16 kHz, soit 32 000 octets par seconde. Les tampons demandés durent 50 ms. `Capture.Add` copie immédiatement les données, car NAudio peut réutiliser son tampon. [Capture.cs](../src/Capture.cs) expose un niveau sonore et découpe au milieu d’une pause de 300 ms. Le seuil suit le bruit ambiant. Les segments durent de 120 à 150 secondes, ou de 8 à 28 secondes en temps réel. Sans pause, la coupe tombe sur les 100 ms les plus calmes. `Capture` est verrouillée, car le fil audio écrit pendant que l’interface lit. La limite globale est une heure.
3. `Stop` demande l’arrêt du micro. `RecordingStopped` programme `Complete` sur le Dispatcher WPF. `Capture.Finish` récupère les segments et rattache une fin très courte au segment précédent. Voir la section Temps réel pour le traitement pendant la capture.
4. `Complete` attend `Live.Finish`, qui traite les segments restants. `Recognize` réessaie sur CPU en cas d’échec GPU hors annulation. `Complete` applique ensuite [Corrections.cs](../src/Corrections.cs) une fois au texte assemblé. La vérification de cible précède l’insertion. En mode progressif, `Desktop.Insert` tape les textes courts, ou tape le début puis colle le reste, pour que tout apparaisse dans la durée choisie (0,4 seconde par défaut, soit 120 caractères tapés au plus). Si le presse-papiers ne peut pas être sauvegardé, le reste est tapé aussi. Le texte en attente peut être récupéré en mémoire si l’insertion échoue. L’historique n’est alimenté qu’après succès et sur activation explicite.

### Temps réel

[Live.cs](../src/Live.cs) est l’unique consommateur des segments d’une dictée, avec ou sans l’option. Sans elle, seul `Finish` est appelé, après l’arrêt du micro. Avec elle, `Start` lance une boucle pendant l’enregistrement.

- **Régulation.** `Capture.Take` coupe à la demande, à la dernière pause connue. Quand le moteur est occupé, le segment grandit et le nombre d’inférences baisse. Aucun échantillon n’est transcrit deux fois dans le texte final, il n’y a donc pas de chevauchement à fusionner.
- **Aperçu.** La fin non validée est transcrite seulement si le moteur est libre et si le coût estimé est inférieur à 500 ms. Le coût de Whisper est presque constant, celui de Parakeet suit la durée. Le résultat va dans la capsule et n’alimente jamais `Text`.
- **Modèles continus.** `Follow` envoie le son nouveau toutes les 250 ms environ avec `Flow.Feed`, puis `Flow.Last` à la fin. Le worker garde l’état. `Capture` conserve l’enregistrement entier : en cas d’échec, `Finish` le transcrit en une fois, sur CPU si la carte graphique est en cause.
- **Échec.** Un segment en erreur retourne dans `Capture`. La boucle s’arrête et `Finish` le reprend après l’enregistrement.
- **Annulation.** `Cancel` annule le jeton et tue l’appel en cours. `Complete` attend toujours la fin de la boucle avant de libérer la session. Une nouvelle dictée ne peut donc pas croiser un ancien résultat.
- **Langue.** En mode automatique, la première langue reconnue est conservée, car la détection double presque le temps de Whisper sur CPU.
- **Priorité.** Le worker passe en priorité inférieure à la normale pendant l’enregistrement, puis revient à la normale.

### Processus de transcription

- `Engine.Prepare` démarre ou réutilise un processus enfant selon le chemin du modèle et le périphérique. `--worker` reçoit le chemin et un indice GPU, négatif pour le CPU. Le préchargement est distinct de la première inférence.
- Les flux standard redirigés servent de canaux binaires. Une requête contient un entier `Flow`, la langue puis les mots du dictionnaire, écrits par `BinaryWriter.Write(string)`, la taille en octets sur 32 bits puis le PCM. La réponse est une chaîne JSON sérialisant `Result`, écrite avec le même préfixe de longueur .NET. Ne pas écrire de diagnostic sur la sortie standard du worker.
- Le protocole est strictement séquentiel. Il n’existe ni identifiant de requête ni multiplexage. Deux appels concurrents à `Run` sur la même instance risquent de mélanger les flux. L’annulation tue le processus actif. Le délai limite est le maximum de cinq minutes et de quatre fois la durée du segment.
- Silero détecte les régions parlées et conserve la plage de la première à la dernière avec une marge. Le chemin du modèle choisit le moteur. Un fichier `.gguf` passe par [Transcribe.cs](../src/Transcribe.cs). Un fichier `.bin` passe par Whisper.net. Un dossier passe par [Parakeet.cs](../src/Parakeet.cs) et Sherpa-ONNX sur CPU.
- [Transcribe.cs](../src/Transcribe.cs) lie transcribe.cpp 0.6.0 par P/Invoke, depuis le sous-dossier `transcribe`. Ses bibliothèques GGML n’ont pas les mêmes noms que celles de Whisper.net et cohabitent dans le worker. La taille de chaque structure est comparée à celle de la bibliothèque au chargement. Sur CPU, le pilote graphique n’est jamais chargé. Whisper demande l’horodatage des segments, sans quoi une phrase à cheval sur deux fenêtres de 30 secondes est perdue. Les messages de la bibliothèque sont ignorés, car ils peuvent contenir du texte.
- Les modèles à fenêtre limitée (`Window` dans le catalogue) reçoivent des morceaux de 20 à 30 secondes. Un modèle multilingue sans détection de langue est précédé d’une détection par Whisper Tiny.
- Une erreur du worker est écrite sur la sortie d’erreur avec le préfixe `HandsFree: ` et remontée à l’interface.
- Le moteur est libéré après chaque dictée, après 5 minutes, 15 minutes ou 1 heure d’inactivité, ou jamais. `Options.Memory` est enregistré par numéro. Conserver ces valeurs et ajouter les nouvelles à la fin.

### Interface et mesures

| Source | Rôle |
| --- | --- |
| [MainWindow.cs](../src/MainWindow.cs) | Navigation, réglages, modèles, historique et tests WPF |
| [TrayMenu.cs](../src/TrayMenu.cs) | Menu de l’icône près de l’horloge |
| [Updates.cs](../src/Updates.cs) | Recherche, téléchargement, vérification et installation des nouvelles versions |
| [Presentation.cs](../src/Presentation.cs) et [Buttons.xaml](../src/Buttons.xaml) | Accueil, capsule sans activation et styles |
| [Welcome.cs](../src/Welcome.cs) | Premier lancement : micro, modèle, première dictée, choix finaux |
| [Install.cs](../installer/Install.cs) | Fenêtre d’installation et de désinstallation, programme distinct |
| [Look.cs](../src/Look.cs) | Couleurs, polices, boutons, étapes et animations communs à l’application et à l’installateur |
| [Theme.cs](../src/Theme.cs) | Barre de titre et éléments communs des pages |
| [Logo.cs](../src/Logo.cs) | Dessin vectoriel et animé du logo, icône de la zone de notification |
| [DictionaryPage.cs](../src/DictionaryPage.cs) | Édition des mots et des substitutions |
| [Vocabulary.cs](../src/Vocabulary.cs) | Recherche des mots attendus par prononciation approchée |
| [Comparison.cs](../src/Comparison.cs) | Comparaison des modèles installés et distance d’édition sur les mots |
| [Downloads.cs](../src/Downloads.cs) | File de téléchargement en arrière-plan, pause, reprise, annulation, nouveaux essais et bandeau de progression |
| [ModelsPage.cs](../src/ModelsPage.cs) | Recherche, filtre par langue et cartes de modèles |
| [Catalog.json](../src/Catalog.json) | Modèles, révisions, empreintes, langues, licences et mesures publiées |
| [Languages.cs](../src/Languages.cs) | Codes et noms des langues, assemblage des écritures sans espaces |
| [Models.cs](../src/Models.cs) | Lecture du catalogue, contrôle SHA-256, téléchargement, préférences et estimation du matériel |

Les différents fichiers de fenêtre forment une même classe partielle. `Draw` reconstruit les contrôles. Éviter de l’appeler à chaque tampon audio. La capsule affiche le niveau et le temps, puis l’état de transcription. `WS_EX_NOACTIVATE` l’empêche de prendre le focus. `SetWindowDisplayAffinity` la masque dans les captures quand elle affiche du texte. Les textes visibles sont choisis par `T(fr, en)`.

`Benchmark` valide le modèle actif sur un extrait anglais, teste les cartes Vulkan disponibles et choisit le calcul automatique. `Compare` utilise une référence commune, sans corrections. Il affiche la médiane de trois essais après préchauffage. Les temps proviennent du worker et excluent le chargement, l’attente dans une file et l’insertion. Ils ne mesurent donc pas la latence perçue après relâchement. `--bench-live` de [LiveBench.cs](../src/LiveBench.cs) rejoue un WAV en temps réel et mesure cette attente, hors insertion.

Un téléchargement n’utilise pas `busy`, réservé au micro, au test de vitesse et à l’import. Le fichier partiel `.part` est la seule trace d’un téléchargement inachevé : sa taille suffit pour proposer la reprise. Rien ne redémarre sans action de l’utilisateur. À la fin, le modèle est activé quand l’application est libre, et seulement si le modèle actif n’a pas changé depuis la demande.

`Flow.Measure` demande la mémoire graphique au worker. Windows met près d’une seconde à la fournir : ne pas l’utiliser pendant une dictée.

`Suggested` choisit le modèle conseillé. Avant le premier test, une carte Vulkan détectée par `--adapters` suffit. `Options.SizeLimit` écarte les modèles au moins aussi gros qu’un modèle mis en avant qui a dépassé trois secondes sur l’extrait de onze secondes.

### Données et installation

| Emplacement | Contenu |
| --- | --- |
| `%LOCALAPPDATA%\Programs\HandsFree` | Installation NSIS par utilisateur, Tiny, Silero et extrait de référence |
| `%LOCALAPPDATA%\HandsFree\config.json` | Réglages, dictionnaire et résultat du test matériel |
| `%LOCALAPPDATA%\HandsFree\history.json` | Les 100 dernières dictées réussies au maximum, en clair si activé |
| `%LOCALAPPDATA%\HandsFree\models` | Modèles optionnels et téléchargements en cours |
| `.cache` et `dist` dans le dépôt | Ressources de compilation et livrables locaux ignorés par Git |

Le choix de modèle est enregistré dans `ModelId`, le nom du fichier pour le catalogue. `ModelIndex` et `Language` ne servent qu’à lire une configuration antérieure à la 1.4.0 : ne pas déplacer les cinq premiers modèles de `Model.All`. `Catalog.json` est dérivé de `src-tauri/src/catalog/catalog.json` de Handy 0.10.3 (MIT), avec des descriptions propres à HandsFree. Une mise à jour d’un fichier de modèle change son nom ou son empreinte : vérifier les modèles déjà installés. [build.ps1](../build.ps1) génère le manifeste de suppression utilisé par [setup.nsi](../installer/setup.nsi). L’installateur envoie le message `0x8002` à la fenêtre pour fermer l’application avec l’accord de l’utilisateur. Il est ignoré pendant une dictée. Voir [THIRD-PARTY.md](../licenses/THIRD-PARTY.md) pour les licences.

Sans `/S`, l’installateur NSIS extrait `HandsFreeSetup.exe` dans un dossier temporaire et lui laisse la main. Ce programme WPF est compilé par `build.ps1` depuis [Install.cs](../installer/Install.cs), [Look.cs](../src/Look.cs) et [Logo.cs](../src/Logo.cs) pour le .NET Framework 4.8 fourni par Windows 11 : ces trois fichiers ne doivent pas employer d’API propre à .NET 10. Il relance l’installateur avec `/S`, lit sa progression dans les octets écrits par ce processus, puis ouvre l’application avec `--at=gauche,haut` et se ferme quand elle est visible. S’il ne peut pas s’ouvrir, les pages NSIS classiques prennent le relais. Les mises à jour automatiques passent par `/S` et ne l’utilisent pas. À la désinstallation, `/MODELS` et `/SETTINGS` ajoutent la suppression des modèles et des données personnelles.
