# HandsFree 1.8.2

Dictée locale dans une centaine de langues pour Windows 11 x64, avec une interface en français et en anglais. Le logiciel est développé en C# avec .NET 10, WPF, NAudio, Silero VAD et transcribe.cpp.

Pour reprendre le développement, consulter la [passation](docs/HANDOFF.md), l’[architecture](docs/ARCHITECTURE.md), la [feuille de route](docs/ROADMAP.md) et l’[historique des versions](CHANGELOG.md).

## Première utilisation

**[Télécharger HandsFree pour Windows 11](https://github.com/Nexkoo/HandsFree/releases/latest/download/HandsFree-Setup.exe)**

> **Contrôle intelligent des applications.** HandsFree n’est pas encore signé. Si cette protection de Windows 11 est activée, elle peut bloquer l’installateur ou l’application, et Windows ne permet pas d’exception pour une seule application. Pour vérifier, ouvrir Sécurité Windows → Contrôle des applications et du navigateur → Contrôle intelligent des applications. La désactiver réduit la protection de tout le PC : ce n’est pas conseillé uniquement pour HandsFree.

1. Lancer `HandsFree-Setup.exe`, puis **Installer**. L’exécutable n’est pas signé : Windows peut afficher un avertissement avant de l’ouvrir. Le logo se dessine pendant la copie des fichiers, puis HandsFree s’ouvre. Tiny et le moteur de transcription sont inclus.
2. Suivre les quatre étapes. **Micro** : parler, le trait suit la voix en direct et rien n’est enregistré. **Modèle** : le modèle conseillé se télécharge en arrière-plan ; un modèle plus léger et un départ **Sans téléchargement** sont aussi proposés. **Première dictée** : appuyer sur le raccourci, parler, appuyer à nouveau : le texte est transcrit sur le PC et s’écrit dans la fenêtre. Comme dans Handy, cette étape attend la fin du téléchargement du modèle choisi, dont la progression s’affiche en bas de la fenêtre. Avec **Sans téléchargement**, Whisper Tiny est utilisé. **Fin** : démarrage avec Windows et mises à jour. Le modèle téléchargé prend ensuite le relais. Une mise à niveau conserve les préférences et ne montre pas ces étapes.
3. Placer le curseur dans le Bloc-notes. Appuyer sur **Ctrl + Espace**, parler, puis appuyer à nouveau. Garder le même champ actif jusqu’à l’insertion. **Échap** annule la dictée.
4. Ouvrir Réglages pour changer de micro, régler le thème ou choisir le comportement du raccourci. **Langue dictée** propose les langues connues du modèle actif, ou une détection automatique. **Basculer**, le choix par défaut, lance la dictée au premier appui et l’arrête au suivant. **Maintenir** écoute tant que les touches sont enfoncées. Le mode Auto combine les deux : un appui de plus de 0,4 seconde s’arrête au relâchement, un appui court attend l’appui suivant. Pour changer le raccourci, cliquer dans le champ, appuyer sur les touches puis valider. Il faut Ctrl, Alt ou Windows, sauf pour F1 à F24.
5. Fermer la fenêtre réduit HandsFree dans la zone de notification. Un clic droit sur l’icône permet de copier la dernière dictée, de changer de modèle ou de micro et de chercher une mise à jour. La dernière dictée reste seulement en mémoire, jusqu’à la suivante.

## Réglages ajoutés en 1.3.1

- **Envoi automatique** appuie sur Entrée ou Ctrl+Entrée après l’écriture. Le message part sans relecture. L’option est désactivée par défaut.
- **Ajouter une espace à la fin** facilite les dictées successives. Elle est ignorée avec l’envoi automatique.
- **Garder le texte dans le presse-papiers** remplace son contenu par la dernière dictée. Elle est exclue de l’historique Windows du presse-papiers.
- **Couper le son du PC pendant l’enregistrement** rétablit le son à la fin, sauf s’il était déjà coupé. Si HandsFree est arrêté de force pendant une dictée, rétablir le son dans Windows.
- **Capsule masquée**, déchargement du modèle après 5 minutes, 15 minutes ou 1 heure, démarrage masqué et icône facultative. Sans icône, relancer HandsFree depuis le menu Démarrer pour rouvrir la fenêtre.

## Transcription en temps réel (1.3.0)

Dans **Réglages → Transcription**, cocher **Transcrire pendant que je parle**. L’option est désactivée par défaut. La dictée est alors découpée aux pauses et traitée au fur et à mesure. Après le relâchement, il ne reste que la fin à transcrire. Le gain concerne les dictées de plus de 8 secondes environ. Une dictée plus courte demande toujours une transcription complète.

**Afficher le texte dans la capsule** montre le texte pendant la dictée. Le blanc est déjà transcrit, le gris peut encore changer. Les corrections du dictionnaire s’appliquent seulement au texte final. Quand cet affichage est actif, Windows masque la capsule dans les captures et les partages d’écran. Sur un moteur lent, la partie provisoire n’est pas calculée et le texte apparaît par blocs.

Le champ reçoit le texte une seule fois, à la fin. Si le moteur échoue pendant la dictée, l’audio restant est traité après l’arrêt, comme sans l’option. Avec la langue automatique de Whisper, la langue reconnue dans le premier passage est conservée jusqu’à la fin de la dictée. Cette option sollicite davantage le processeur ou la carte graphique, surtout avec l’affichage du texte.

Les modèles marqués **texte en continu** écrivent sans découpage, environ toutes les 250 ms. Ils gardent toute la dictée en mémoire et la reprennent depuis le début en cas d’échec. Le dictionnaire s’applique à leur texte final, sans indice avant l’écoute.

## Dictionnaire et corrections

Dans **Dictionnaire**, saisir seulement le mot ou le nom attendu, par exemple `MC Mindlab`, puis **Ajouter**. HandsFree compare la prononciation du texte reconnu avec ce mot, y compris les sigles épelés en français ou en anglais. « MC Main Lab » ou « aime si mind lab » deviennent ainsi « MC Mindlab ». Whisper, Parakeet, Qwen3-ASR, Granite et Fun-ASR reçoivent aussi ces mots avant l’écoute, ce qui améliore la reconnaissance. Les mots de trois sons ou moins doivent être reconnus à l’identique. Un mot du dictionnaire peut remplacer un mot courant presque homophone : vérifier les noms courts avec une courte dictée.

Si une même erreur revient toujours, remplir aussi **Entendu comme**, par exemple `next co` pour `Nexko`. Ce remplacement exact est prioritaire. La liste permet de modifier et de retirer chaque entrée. Les corrections s’appliquent après reconnaissance, avant l’insertion et l’historique. Elles fonctionnent avec tous les modèles. La casse du texte reconnu est ignorée. La correspondance la plus longue est prioritaire et une règle personnelle remplace la règle technique identique. Le texte de remplacement est littéral.

Trois options indépendantes sont désactivées par défaut. Le vocabulaire technique rétablit par exemple GitHub, TypeScript ou C#. Le nettoyage retire les hésitations isolées comme « euh » et « um ». « Um » est conservé en allemand et en portugais, où c’est un mot courant. La typographie française ajuste l’espace des guillemets et des signes doubles. Ces règles s’appliquent à toutes les langues quand elles sont activées. Désactiver le nettoyage pour la transcription mot à mot ou les commandes contenant de la ponctuation. Les règles sont stockées en clair avec les préférences locales dans `config.json`.

## Comparer les modèles

Le lien **Comparer les modèles installés**, dans **Modèles**, teste chaque modèle installé sur CPU et sur la carte graphique Vulkan sélectionnée. Le test utilise le texte brut, sans correction. Les modèles qui ne connaissent pas l’anglais demandent un WAV personnel. Il ne modifie ni le modèle actif ni le dictionnaire. Utiliser l’extrait anglais fourni ou choisir un WAV PCM mono 16 bits à 16 kHz, de 1 à 30 secondes. Pour mesurer la précision, saisir la transcription attendue.

Chaque ligne indique la médiane de trois passages après préchauffage, hors chargement du modèle. **Voir le texte** affiche la transcription. La mémoire affichée est celle du processus de calcul. Le taux d’erreur par mot est le nombre de substitutions, suppressions et insertions divisé par le nombre de mots de référence. La casse et la ponctuation sont ignorées. Le taux peut dépasser 100 %. Sans référence, un tiret est affiché. Comparer plusieurs extraits représentatifs avant de choisir un modèle. Les résultats restent en mémoire jusqu’au changement d’écran.

## Choisir un modèle

**Modèles** présente 75 modèles issus du catalogue de [Handy](https://github.com/cjpais/Handy), dont 31 mis en avant, plus Whisper Tiny fourni avec HandsFree. Rechercher un nom ou une langue, ou filtrer par langue : les modèles sont alors classés par taux d’erreur. Chaque ligne indique la taille et le taux d’erreur publié. La flèche affiche les langues, la vitesse estimée et la licence. Les taux et les vitesses viennent des mesures du projet Handy, pas de ce PC.

| Besoin | Modèle conseillé | Taille |
| --- | --- | ---: |
| Français et 13 autres langues, avec une carte graphique | Cohere Transcribe 2 | 2,2 Gio |
| Les mêmes langues, sur tous les PC | Cohere Transcribe 2 Nano | 503 Mio |
| 25 langues européennes | Parakeet Ultra | 706 Mio |
| Anglais en continu | Parakeet Unified English | 697 Mio |
| Chinois, cantonais, langues asiatiques | Qwen3-ASR | 0,8 ou 2 Gio |
| Russe | GigaAM v3 E2E-RNN-T | 261 Mio |
| Langues moins courantes | Whisper Large v3 ou Turbo | 1,6 ou 0,8 Gio |

**Installer** récupère un fichier depuis Hugging Face, vérifie son empreinte SHA-256 puis active le modèle, sauf si un autre a été choisi entre-temps. La dictée reste disponible. Un bandeau au bas de la fenêtre indique la progression et le temps restant. **Pause** conserve la partie reçue et la place dans la file, **Annuler** la supprime. Une coupure de connexion est suivie de nouveaux essais automatiques. Après un redémarrage, **Reprendre** continue le téléchargement. **Importer** accepte le même fichier GGUF, déjà présent sur le PC. Les modèles Voxtral demandent une carte graphique puissante et environ 5 Gio de mémoire graphique.

**Langue.** Un modèle qui ne détecte pas la langue, comme Canary, est précédé d’une écoute rapide par Whisper Tiny en mode automatique. Choisir la langue évite cette étape et les erreurs de détection. Si le modèle actif ne connaît pas la langue choisie, HandsFree le signale et passe en automatique.

**Modèles des versions précédentes.** Les fichiers Whisper et Parakeet Ultra déjà installés restent utilisables avec leur moteur d’origine, mention « ancien moteur ». Leur équivalent dans le catalogue est en général plus rapide, et Parakeet Ultra y utilise la carte graphique. Après son installation, l’ancien fichier peut être supprimé depuis la même page.

**Licences.** Les modèles dont la licence interdit l’usage commercial sont exclus. La licence Moonshine Community limite l’usage commercial des petits modèles Moonshine non anglais, et MedASR suit les conditions Health AI de Google. Consulter le lien de chaque modèle. Voxtral Small 24B est exclu, car il dépasse 25 Gio.

Le test de l’accueil compare le CPU à chaque carte Vulkan sur le modèle actif, puis le mode Auto garde le plus rapide. Les chiffres indiquent la RAM et, si les compteurs Windows sont disponibles, la mémoire graphique dédiée. La recommandation dépend de la langue, de la RAM, de la carte graphique et des mesures publiées. Le tout premier chargement sur une carte graphique peut prendre une dizaine de secondes, le temps que le pilote se prépare. En cas d’échec GPU, l’application continue sur CPU jusqu’au prochain démarrage, test ou changement du réglage Calcul.

## Confidentialité

L’audio reste en mémoire. La transcription fonctionne hors ligne. Seul un téléchargement de modèle demandé par l’utilisateur nécessite Internet. L’historique est désactivé par défaut. Activé, il conserve les 100 dernières dictées en clair dans `%LOCALAPPDATA%\HandsFree\history.json`. Le désactiver ne supprime pas les anciennes entrées. Le bouton **Tout effacer** les retire. Les préférences et les modèles téléchargés se trouvent dans le même dossier.

La dictée s’arrête au bout d’une heure. Sans l’option temps réel, le moteur traite des segments d’au plus 150 secondes, coupés à une pause après deux minutes. Avec elle, les segments durent de 8 à 28 secondes. Sans pause, la coupe se fait au moment le plus calme et peut affecter un mot. L’audio non compressé occupe environ 110 Mio par heure avant le traitement. Un changement de fenêtre bloque l’insertion et rend le texte récupérable dans HandsFree. Les champs ayant des identifiants Windows distincts sont également vérifiés. Plusieurs champs web peuvent partager le même identifiant. Le texte récupéré reste en mémoire jusqu’à son effacement manuel ou la fermeture du logiciel. Les applications lancées en administrateur peuvent refuser la saisie. **Réglages → Écriture du texte** propose trois modes. **Progressive** vise une durée maximale, 0,4 seconde par défaut et réglable de 0,1 à 3 secondes : un texte court est tapé, un texte long est tapé au début puis collé. Échap arrête l’écriture en cours. **Collage direct** colle tout. **Frappe seule** n’utilise jamais le presse-papiers et sa durée dépend de la longueur et de l’application. Le collage par Ctrl+V utilise temporairement le presse-papiers Windows. Choisir **Frappe seule** pour les applications qui n’acceptent pas Ctrl+V, comme certains terminaux. Des gestionnaires tiers peuvent lire son contenu et la restauration des formats complexes peut échouer. La confidentialité du texte inséré dépend ensuite de l’application destinataire.

Pour désinstaller, ouvrir **Paramètres Windows → Applications → Applications installées → HandsFree**. HandsFree se ferme tout seul. Deux choix facultatifs effacent les modèles téléchargés, puis les réglages, le dictionnaire et l’historique. Sans eux, tout est conservé pour une prochaine installation.

## Nouveautés de la 1.1.0

Dans **Réglages**, choisir le thème Windows, clair ou sombre. La capsule affiche le niveau réel du micro, le temps écoulé et une croix pour annuler. Elle se place en haut, au centre ou en bas de l’écran principal. Les sons de début et de fin sont facultatifs. Les animations respectent les préférences de Windows.

Le mode mémoire automatique précharge le modèle et libère le moteur après cinq minutes sans utilisation. Le mode économie ne précharge rien. Si un micro sélectionné disparaît, vérifier la liste dans Réglages. Deux périphériques portant le même nom peuvent être confondus.

À partir de la 1.7.0, HandsFree demande à GitHub s’il existe une nouvelle version, au démarrage puis une fois par jour, la télécharge et vérifie son empreinte SHA-256. Aucune information sur toi ni sur tes dictées n’est envoyée. GitHub compte les téléchargements de chaque fichier, sans identifiant ajouté par HandsFree. **Installer** remplace les fichiers et rouvre l’application. La recherche automatique se désactive dans **Réglages → Application**. Depuis une version plus ancienne, lancer directement le nouvel installateur. Pour relancer la comparaison, choisir **Mesurer** sur l’accueil. Après le premier lancement ou un changement de modèle, ce test se lance quand la fenêtre est fermée près de l’horloge, sans la bloquer.

## Développement

Prérequis de compilation sous Windows x64 : SDK .NET 10 et Build Tools Visual Studio 2022 avec les fichiers redistribuables Visual C++ x64. Exécuter `.\build.ps1` dans PowerShell depuis la racine du dépôt. Le script restaure les dépendances, vérifie les téléchargements, teste le moteur et génère l’installateur NSIS autonome.

Sur un compte sans installation existante, `.\scripts\smoke.ps1` vérifie installation, mise à niveau, transcription CPU, silence, interface bilingue, raccourci et désinstallation. Le test modifie temporairement le menu Démarrer et l’inscription aux applications Windows.

Pour tester aussi le comparateur avec les modèles déjà installés, définir `$env:HF_COMPARE_TEST='1'` avant la compilation. Ce test peut durer plusieurs minutes.

Tests complémentaires en session déverrouillée

```powershell
.\.cache\release\HandsFree.exe --test-insertion | Out-Host
.\.cache\release\HandsFree.exe --test gpu | Out-Host
```

Sélectionner le champ de test pour vérifier la saisie Unicode. Pour un essai réel, utiliser le Bloc-notes, puis vérifier les deux modes, l’annulation et le changement de fenêtre. Voir aussi [l’architecture](README.md#architecture) et les [licences tierces](licenses/THIRD-PARTY.md).

## Signature et confidentialité

Les versions GitHub ne sont pas encore signées. HandsFree Voice, la version du Microsoft Store publiée par MCMinelab, est signée par Microsoft. HandsFree prépare sa demande au programme de SignPath Foundation pour les projets open source. Le texte de référence, exigé par ce programme, est la [politique de signature en anglais](README.md#code-signing-policy). [Nexko](https://github.com/Nexkoo) écrit, relit et approuve chaque version.

HandsFree n’a ni compte, ni télémétrie, ni serveur. Ta voix, tes dictées et tes réglages ne sont jamais envoyés. L’application se connecte à Internet dans deux cas seulement :

- **Mises à jour.** Elle demande à [GitHub](https://docs.github.com/fr/site-policy/privacy-policies/github-general-privacy-statement) s’il existe une nouvelle version, au démarrage et une fois par jour, puis la télécharge. C’est activé par défaut. La dernière étape du premier lancement et **Réglages → Application** permettent de le désactiver. HandsFree Voice ne le fait jamais : le Microsoft Store la met à jour.
- **Modèles.** Elle télécharge un modèle depuis [Hugging Face](https://huggingface.co/privacy) quand tu le demandes.

Comme n’importe quel site, ces services reçoivent ton adresse IP. HandsFree n’ajoute aucun identifiant aux requêtes.
