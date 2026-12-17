# Feuille de route

La 1.8.0 est la première version publiée. Voir le [journal](../CHANGELOG.md). Les sections suivantes décrivent des objectifs proposés. Elles ne constituent ni des fonctionnalités acquises ni une autorisation de publier.

## 1.3.0 — Transcription progressive (implémentée et essayée au micro)

**Objectif utilisateur.** Voir le texte se former dans une capsule pendant la dictée et réduire l’attente après le relâchement. Le champ cible reçoit une seule insertion finale.

### Ordre d’implémentation proposé

1. Mesurer la 1.2.0 sur des WAV français et anglais. Mesurer séparément le temps du premier aperçu, le délai entre arrêt et texte final disponible, le délai jusqu’à l’insertion et la mémoire maximale. Comparer à matériel et modèle identiques, à froid et à chaud.
2. Prototyper un traitement par fenêtres sur le PCM existant. Séparer le préfixe stabilisé de la portion révisable. Utiliser une file bornée et un seul consommateur par moteur. En cas de retard, permettre de sauter des aperçus obsolètes en préservant l’audio utile au résultat final. Ne pas retraiter toute la dictée à chaque rafraîchissement.
3. Afficher l’hypothèse provisoire dans une capsule facultative sans prise de focus. Prévoir un moyen simple de masquer le texte pour une présentation ou un écran partagé. Respecter les deux langues, les thèmes, les trois positions et la réduction des animations.
4. Finaliser le dernier segment, assembler sans doublon et appliquer les corrections une seule fois, y compris les expressions à cheval sur deux segments. Conserver un mode de traitement à l’arrêt pour les machines lentes et en cas d’échec du mode progressif.
5. Intégrer le tout dans le cycle d’annulation, le repli GPU et la récupération de texte. Documenter les performances mesurées et les compromis avant de choisir les réglages par défaut.

### Critères de validation

- [ ] Un extrait assez long produit un aperçu avant la fin. Aucun fragment provisoire ne rejoint le presse-papiers, l’historique, les journaux ou la fenêtre cible.
- [ ] Test déterministe sur des tampons PCM rejoués, avec silence, pause, répétition volontaire, chevauchement, fin courte et correction traversant une coupure.
- [ ] Une annulation ou une nouvelle session invalide les réponses tardives. Échap n’insère rien. Un changement de cible restitue le texte dans HandsFree. Tester aussi le débranchement du micro.
- [ ] Le débit reste maîtrisé sur CPU avec un moteur artificiellement ralenti. Tester Whisper CPU et Vulkan ainsi que Parakeet CPU et le repli après erreur. Signaler les configurations indisponibles.
- [ ] Comparer la latence finale et le taux d’erreur à la version précédente sur les mêmes extraits. Documenter toute régression et vérifier les modes maintien et bascule en session interactive.
- [ ] Compiler le paquet 1.3.0, vérifier l’installation et la mise à niveau sur un profil de test, mettre à jour les deux README et le journal.

## 1.4.0 — Modèles et langues (implémentée)

Catalogue au niveau de Handy, moteur transcribe.cpp sur CPU et Vulkan, une centaine de langues dictées, modèles en continu. Parakeet Ultra utilise désormais la carte graphique. Les anciens moteurs restent pour les fichiers déjà installés. Leur retrait demande l’accord du propriétaire.

## 1.5.0 — Premier lancement et téléchargements (implémentée)

Configuration automatique, test du micro, téléchargements en arrière-plan, première dictée plus rapide et fermeture de l’application par l’installateur. Le démarrage a été mesuré entre 0,5 et 1 seconde et n’a pas demandé de travail.

## 1.6.0 — Refonte visuelle (implémentée)

Direction « Un seul trait » d’après le logo du propriétaire, écrans réorganisés, page Modèles allégée et capsule retravaillée. La 1.6.1 affine les animations, le bandeau de téléchargement et la durée d’écriture.

## 1.7.0 — Mises à jour et menu de l’icône (implémentée)

Recherche, téléchargement et installation des nouvelles versions, menu de la zone de notification redessiné.

## 1.8.0 — Installation et premier lancement (implémentée)

Fenêtre d’installation et de désinstallation dessinée autour du logo, premier lancement en quatre étapes avec micro et dictée réels.

## 1.9.0 — Dicter et traduire (validée le 15 décembre 2026, à lancer)

Un second raccourci écoute dans la langue de l’utilisateur et insère le texte traduit dans la langue choisie au préalable. Le texte d’origine reste récupérable. Tout reste hors ligne.

- **Raccourcis par défaut.** Dictée : Ctrl + Espace, déjà livré en 1.8.2. Dicter et traduire : Ctrl + Alt + Espace. Mêmes modes que la dictée (basculer, maintenir, auto). Les nouveaux défauts valent pour les nouvelles installations. Une configuration existante garde son raccourci de dictée ; si c’est Ctrl + Alt + Espace, le raccourci de traduction reste à choisir. Ctrl + Espace sert aussi à changer de méthode de saisie en chinois et en japonais et à l’autocomplétion de certains éditeurs : le signaler dans les réglages en cas d’échec d’enregistrement.
- **Langue d’arrivée.** Choisie dans les réglages et dans le menu de l’icône. Le bandeau d’écoute affiche la direction, par exemple FR → EN.
- **Moteur.** Tencent Hy-MT3 1.8B, choisi après essai par le propriétaire (Apache 2.0, 102 langues, GGUF officiel), exécuté par llama.cpp dans un processus isolé comme le moteur de dictée, téléchargé à la demande avec empreinte vérifiée. Lire le fichier de licence complet avant intégration. Whisper peut traduire directement vers l’anglais : à comparer à Hy-MT3 avant de choisir le chemin vers l’anglais. NLLB est exclu (licence non commerciale).
- **Installation et premier lancement.** Présenter clairement les deux fonctions et leurs raccourcis dans l’installateur et le premier lancement, sans imposer le téléchargement du modèle de traduction.
- **Tests.** Test ciblé pour la traduction, la migration des raccourcis et la récupération du texte d’origine. Mesurer vitesse et mémoire sur CPU.

## 1.10.0 — Interface en sept langues

Garder le français et l’anglais, ajouter l’espagnol, l’allemand, le portugais du Brésil, l’italien et le japonais, installateur compris. Sortir les textes du code vers un fichier par langue. Pas de langue de droite à gauche à ce stade. Prévoir une relecture par des locuteurs natifs.

## Plus tard — Reformulation locale facultative

Étudier un petit modèle de langage local après la transcription. Commencer par le texte brut et une correction légère avant les profils professionnel, courriel, développement et rédaction de prompts. Comparer mémoire, vitesse, qualité en français et anglais et licence de redistribution. L’utilisateur garde le texte original en cas d’erreur. Le téléchargement est volontaire et le traitement reste hors ligne.

## Plus tard — Distribution

Préparer la signature Windows, la vérification des mises à jour, les tests de migration et de désinstallation et la diffusion des versions. Distinguer compilation locale, automatisation distante, publication GitHub et site public. Faire valider les destinations et la gestion des certificats avant toute opération externe. Tester sur AMD, Intel, NVIDIA et CPU seul.

## 2.0.0 — Autres plateformes

Étudier macOS et Linux, puis Windows ARM64 selon les besoins. Inventorier d’abord les dépendances à WPF, aux API Win32, aux pilotes audio et aux bibliothèques natives. Ne décider d’une migration d’interface qu’après avoir mesuré le coût de portage et les limites techniques.
