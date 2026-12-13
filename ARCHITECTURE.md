# Architecture de HandsFree 1.3.0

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
    H --> I[Whisper CPU ou Vulkan]
    H --> J[Parakeet Ultra CPU]
    I --> K[Assemblage puis Corrections.Apply]
    J --> K
    K --> L[Desktop.Insert]
    L --> M[Succès et historique facultatif]
    L --> N[Échec et texte récupérable]
```

Le projet [HandsFree.csproj](HandsFree.csproj) génère un seul exécutable autonome Windows x64. Le mode de lancement détermine son rôle. [Engine.cs](Engine.cs) contient le point d’entrée STA, le verrou d’instance de l’application, les commandes de test, la sonde Vulkan et le processus de transcription.

### Capture et durée de vie

1. [Desktop.cs](Desktop.cs) enregistre le raccourci global. Le gestionnaire de messages de [Dictation.cs](Dictation.cs) déclenche la dictée en maintien ou en bascule. `Start` mémorise la fenêtre active et le champ natif exposé par Windows. Échap est réservé pendant l’opération quand le système le permet.
2. NAudio fournit du PCM mono 16 bits à 16 kHz, soit 32 000 octets par seconde. Les tampons demandés durent 50 ms. `Capture.Add` copie immédiatement les données, car NAudio peut réutiliser son tampon. [Capture.cs](Capture.cs) expose un niveau sonore et découpe au milieu d’une pause de 300 ms. Le seuil suit le bruit ambiant. Les segments durent de 120 à 150 secondes, ou de 8 à 28 secondes en temps réel. Sans pause, la coupe tombe sur les 100 ms les plus calmes. `Capture` est verrouillée, car le fil audio écrit pendant que l’interface lit. La limite globale est une heure.
3. `Stop` demande l’arrêt du micro. `RecordingStopped` programme `Complete` sur le Dispatcher WPF. `Capture.Finish` récupère les segments et rattache une fin très courte au segment précédent. Voir la section Temps réel pour le traitement pendant la capture.
4. `Complete` attend `Live.Finish`, qui traite les segments restants. `Recognize` réessaie sur CPU en cas d’échec GPU hors annulation. `Complete` applique ensuite [Corrections.cs](Corrections.cs) une fois au texte assemblé. La vérification de cible précède l’insertion. En mode progressif, `Desktop.Insert` tape au plus 120 caractères, ou tape le début puis colle le reste. Si le presse-papiers ne peut pas être sauvegardé, tout est tapé. Le texte en attente peut être récupéré en mémoire si l’insertion échoue. L’historique n’est alimenté qu’après succès et sur activation explicite.

### Temps réel

[Live.cs](Live.cs) est l’unique consommateur des segments d’une dictée, avec ou sans l’option. Sans elle, seul `Finish` est appelé, après l’arrêt du micro. Avec elle, `Start` lance une boucle pendant l’enregistrement.

- **Régulation.** `Capture.Take` coupe à la demande, à la dernière pause connue. Quand le moteur est occupé, le segment grandit et le nombre d’inférences baisse. Aucun échantillon n’est transcrit deux fois dans le texte final, il n’y a donc pas de chevauchement à fusionner.
- **Aperçu.** La fin non validée est transcrite seulement si le moteur est libre et si le coût estimé est inférieur à 500 ms. Le coût de Whisper est presque constant, celui de Parakeet suit la durée. Le résultat va dans la capsule et n’alimente jamais `Text`.
- **Échec.** Un segment en erreur retourne dans `Capture`. La boucle s’arrête et `Finish` le reprend après l’enregistrement.
- **Annulation.** `Cancel` annule le jeton et tue l’appel en cours. `Complete` attend toujours la fin de la boucle avant de libérer la session. Une nouvelle dictée ne peut donc pas croiser un ancien résultat.
- **Langue.** En mode automatique, la première langue reconnue est conservée, car la détection double presque le temps de Whisper sur CPU.
- **Priorité.** Le worker passe en priorité inférieure à la normale pendant l’enregistrement, puis revient à la normale.

### Processus de transcription

- `Engine.Prepare` démarre ou réutilise un processus enfant selon le chemin du modèle et le périphérique. `--worker` reçoit le chemin et un indice GPU, négatif pour le CPU. Le préchargement est distinct de la première inférence.
- Les flux standard redirigés servent de canaux binaires. Une requête contient la langue puis les mots du dictionnaire, écrits par `BinaryWriter.Write(string)`, la taille en octets sur 32 bits puis le PCM. La réponse est une chaîne JSON sérialisant `Result`, écrite avec le même préfixe de longueur .NET. Ne pas écrire de diagnostic sur la sortie standard du worker.
- Le protocole est strictement séquentiel. Il n’existe ni identifiant de requête ni multiplexage. Deux appels concurrents à `Run` sur la même instance risquent de mélanger les flux. L’annulation tue le processus actif. Le délai limite est le maximum de cinq minutes et de quatre fois la durée du segment.
- Silero détecte les régions parlées et conserve la plage de la première à la dernière avec une marge. Whisper.net traite le fichier GGML avec langue automatique, française ou anglaise. Un dossier de modèle sélectionne [Parakeet.cs](Parakeet.cs), avec Sherpa-ONNX sur CPU, langue automatique et fenêtres de 20 à 30 secondes pour les extraits longs.
- Le mode mémoire automatique libère le moteur après cinq minutes d’inactivité. Les autres choix permettent la libération après utilisation ou le maintien en mémoire.

### Interface et mesures

| Source | Rôle |
| --- | --- |
| [MainWindow.cs](MainWindow.cs) | Navigation, réglages, modèles, historique, zone de notification et tests WPF |
| [Presentation.cs](Presentation.cs) et [Buttons.xaml](Buttons.xaml) | Assistant, tableau de bord, thèmes, capsule sans activation et styles |
| [DictionaryPage.cs](DictionaryPage.cs) | Édition et aperçu local des mots et des substitutions |
| [Vocabulary.cs](Vocabulary.cs) | Recherche des mots attendus par prononciation approchée |
| [Comparison.cs](Comparison.cs) | Comparaison des modèles installés et distance d’édition sur les mots |
| [Models.cs](Models.cs) | Catalogue, contrôle SHA-256, téléchargement, préférences et estimation du matériel |

Les différents fichiers de fenêtre forment une même classe partielle. `Draw` reconstruit les contrôles. Éviter de l’appeler à chaque tampon audio. La capsule affiche le niveau et le temps, puis l’état de transcription. `WS_EX_NOACTIVATE` l’empêche de prendre le focus. `SetWindowDisplayAffinity` la masque dans les captures quand elle affiche du texte. Les textes visibles sont choisis par `T(fr, en)`.

`Benchmark` valide le modèle actif sur un extrait anglais, teste les cartes Vulkan disponibles pour Whisper et choisit le calcul automatique. `Compare` utilise une référence commune, sans corrections. Il affiche la médiane de trois essais après préchauffage. Les temps proviennent du worker et excluent le chargement, l’attente dans une file et l’insertion. Ils ne mesurent donc pas la latence perçue après relâchement. `--bench-live` de [LiveBench.cs](LiveBench.cs) rejoue un WAV en temps réel et mesure cette attente, hors insertion.

### Données et installation

| Emplacement | Contenu |
| --- | --- |
| `%LOCALAPPDATA%\Programs\HandsFree` | Installation NSIS par utilisateur, Tiny, Silero et extrait de référence |
| `%LOCALAPPDATA%\HandsFree\config.json` | Réglages, dictionnaire et résultat du test matériel |
| `%LOCALAPPDATA%\HandsFree\history.json` | Les 100 dernières dictées réussies au maximum, en clair si activé |
| `%LOCALAPPDATA%\HandsFree\models` | Modèles optionnels et téléchargements en cours |
| `.cache` et `dist` dans le dépôt | Ressources de compilation et livrables locaux ignorés par Git |

Le choix de modèle est un indice dans `Model.All`. Garder l’ordre pour les anciennes configurations ou écrire une migration. [build.ps1](build.ps1) génère le manifeste de suppression utilisé par [setup.nsi](setup.nsi). L’utilisateur choisit séparément de supprimer les modèles supplémentaires, les préférences et l’historique. Voir [THIRD-PARTY.md](THIRD-PARTY.md) pour les licences.
