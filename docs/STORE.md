# Fiche Microsoft Store — HandsFree Voice

Textes à coller dans Partner Center. Les captures se régénèrent avec la commande ci-dessous, HandsFree quitté pour libérer son raccourci. Chacune fait 1920 × 1080 et utilise des réglages vierges.

```powershell
$env:HF_SHOTS = "$PWD\.cache\store"; .\.cache\dev\HandsFree.exe --test-ui; $env:HF_SHOTS = $null
```

Fichiers `fr-0` accueil, `fr-1` modèles, `fr-2` réglages, `fr-4` dictionnaire, `fr-6` premier lancement. Les mêmes numéros existent pour `en`.

## Propriétés

- Catégorie : Productivité.
- Politique de confidentialité : https://github.com/Nexkoo/HandsFree#privacy-policy
- Site web : https://github.com/Nexkoo/HandsFree
- Contact du support : https://github.com/Nexkoo/HandsFree/issues
- Configuration requise : microphone.

## Classification par âge (questionnaire IARC)

Catégorie : application, pas un jeu. Réponse « Non » à chaque question : pas de violence, pas de contenu pour adultes, pas d’échange entre utilisateurs, pas de partage de position, pas d’achat, pas de navigation web libre. Le résultat attendu est la classification la plus basse (PEGI 3 / Tout public).

## Fiche en français

**Nom** : HandsFree Voice

**Description**

Dicte au lieu de taper, dans n’importe quelle application de Windows. Appuie sur Ctrl + Espace, parle, appuie à nouveau : le texte s’écrit là où se trouve ton curseur.

Tout se passe sur ton PC. Ta voix n’est jamais envoyée sur Internet, il n’y a ni compte ni télémétrie, et la dictée fonctionne hors ligne. HandsFree reconnaît une centaine de langues. Le modèle Whisper Tiny est inclus. Des modèles plus précis, comme Parakeet ou Cohere Transcribe, se téléchargent en un clic quand tu le décides. HandsFree utilise ta carte graphique si elle est compatible, et sinon le processeur.

**Fonctionnalités**

- Dictée dans toutes les applications, au curseur
- Traitement 100 % local, sans compte ni télémétrie
- Une centaine de langues, avec détection automatique
- Modèles au choix, du plus léger au plus précis
- Dictionnaire pour les noms propres, les marques et le vocabulaire technique
- Transcription pendant que tu parles, pour les longues dictées
- Raccourci modifiable : basculer, maintenir ou mode auto
- Thèmes clair et sombre, interface en français et en anglais

**Mots-clés** : dictée, reconnaissance vocale, voix, transcription, speech to text, Whisper, hors ligne

**Nouveautés de cette version** : Première version sur le Microsoft Store. Les mises à jour arrivent désormais par le Store.

## Store listing in English

**Name**: HandsFree Voice

**Description**

Dictate instead of typing, in any Windows app. Press Ctrl + Space, speak, press again: the text appears where your cursor is.

Everything stays on your PC. Your voice is never sent over the internet, there is no account and no telemetry, and dictation works offline. HandsFree recognizes about a hundred languages. The Whisper Tiny model is included. More accurate models, such as Parakeet or Cohere Transcribe, download in one click when you choose. HandsFree uses your graphics card when it can, and the processor otherwise.

**Features**

- Dictation in every app, at the cursor
- 100% local processing, no account, no telemetry
- About a hundred languages, with automatic detection
- Choice of models, from the lightest to the most accurate
- Dictionary for names, brands and technical words
- Transcription while you speak, for long dictations
- Custom shortcut: toggle, hold or auto
- Light and dark themes, French and English interface

**Keywords**: dictation, speech recognition, voice typing, transcription, speech to text, Whisper, offline

**What's new in this version**: First release on the Microsoft Store. Updates now come through the Store.

## Capacité restreinte runFullTrust (à coller en anglais)

HandsFree Voice is a desktop dictation app built with WPF and .NET. It needs runFullTrust because it must (1) register a global keyboard shortcut (RegisterHotKey) so the user can start dictation from any app, (2) type the transcribed text into the app that has the focus, with SendInput or a temporary clipboard paste, and (3) run a local speech recognition engine (whisper.cpp / ONNX) on the CPU or GPU. No audio or text leaves the PC.

## Notes pour la certification (à coller en anglais)

No account or sign-in is needed. On first launch, a four-step welcome appears: microphone check, model choice (choose "No download" to use the included Whisper Tiny model offline), a first dictation (it waits until the chosen model is downloaded), and the startup option. To test dictation, open Notepad, click in it, press Ctrl + Space, speak a sentence, then press Ctrl + Space again: the text is typed into Notepad after a short processing time. Esc cancels a dictation. The app connects to the internet only when the user downloads an optional model from Hugging Face. Closing the window keeps the app in the notification area; "Quit" is in Settings → Application.
