# Historique de HandsFree

Les numéros correspondent aux versions de l’application. Les installateurs sont produits localement. Un tag source ne signifie pas qu’un binaire signé est disponible sur GitHub.

## 1.2.0

- Dictionnaire personnel avec aperçu, remplacement littéral et priorité à l’expression la plus longue.
- Options de vocabulaire technique, de suppression des hésitations et de typographie française.
- Comparaison locale des modèles installés sur un même extrait. Temps médian, mémoire, transcription et taux d’erreur par mot avec référence.
- Écrans WPF bilingues Dictionnaire et Comparer. Tests intégrés des corrections et de la distance d’édition.

## 1.1.1

- Parakeet Ultra via Sherpa-ONNX sur CPU, en reconnaissance multilingue automatique.
- Import d’un dossier ou téléchargement de quatre fichiers ONNX INT8 et de vocabulaire avec contrôle SHA-256. Traitement par fenêtres pour les enregistrements longs.
- Ajout des licences et vérification de l’import, de la parole, du silence et du découpage.

Cette étape a donné lieu à un installateur local. Son code a été intégré dans le même instantané Git que la 1.2.0.

## 1.1.0

- Assistant de départ, thèmes, cartes de modèles et capsule de dictée animée avec niveau sonore, annulation et sons facultatifs.
- Comparaison CPU et périphériques Vulkan, préchargement, mesure de mémoire et suivi des microphones.
- Limite de dictée portée à une heure avec segmentation en mémoire.

## 1.0.1

- Meilleure vérification de la cible d’insertion et conservation des dictées récupérées en mémoire jusqu’à effacement.
- Réinitialisation du moteur après erreur, tests d’interface isolés et version de l’installateur pilotée par le projet.

## 1.0.0

- Première version Windows 11 x64 en .NET 10 et WPF. Capture NAudio, Silero VAD et Whisper via whisper.cpp sur CPU ou Vulkan.
- Raccourcis globaux, maintien ou bascule, insertion Unicode ou collage, historique facultatif et gestion des modèles.
- Installateur et désinstalleur NSIS par utilisateur avec Tiny fourni.
