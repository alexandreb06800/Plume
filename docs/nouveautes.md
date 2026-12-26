# Nouveautés de Plume

Toutes les versions, de la plus récente à la plus ancienne. Plume affiche les cinq dernières dans Réglages → Aide.

## 5.4.23

Réglages mieux rangés : un onglet par sujet (sept onglets), la clé Groq en premier dans « Connexion et IA », des noms plus simples. Menu de la pastille : tes styles d'abord, à choisir aussi avec les touches 1 à 9. Pastille plus discrète au repos, elle grandit quand tu t'en approches. Transcription ratée (réseau, limite de Groq) : « Réessayer la dernière dictée » dans les deux menus, pendant 10 minutes. Ce que tu copies pendant qu'un style travaille n'est plus perdu. Plume dit pourquoi elle ne répond pas quand le micro tarde à s'ouvrir ou que la fenêtre est ouverte en administrateur. Un modèle ajouté à la main est conservé. La suppression d'un style se confirme dans sa fiche.

## 5.4.22

Réglages, menu et fenêtres plus lisibles : raccourcis en entier, étoiles visibles en sombre, icônes rétablies, navigation au clavier repérable. Une confirmation avant de supprimer un style. « Annuler » la saisie d'une clé ne remplace plus la clé enregistrée. Un style avec voix ne peut plus recouvrir une sélection lue trop tôt. Recliquer sur la pastille ferme son menu. Une mise à jour attend la fin de ta dictée. Le test du micro ne se fige plus, et la première dictée est un peu plus rapide.

## 5.4.21

Texte plus sûr : une réponse coupée par le modèle ne remplace plus ta sélection, et le texte n'est collé que si la bonne fenêtre est devant (sinon Plume te prévient). Micro coupé : ce qui était déjà enregistré est traité ; dictée muette : un message l'explique. Réglages enregistrés tout de suite (modèle, clé collée, micro). L'icône revient après un redémarrage de l'Explorateur. Pastille correcte quelle que soit l'échelle de l'écran, textes plus lisibles, noms pour les lecteurs d'écran. « Vérifier les modèles » contrôle aussi l'assistant et les styles. Une mise à jour figée s'arrête avec un message.

## 5.4.20

Micro coupé : si rien n'a été capté, Plume le dit au lieu de s'arrêter en silence. En mode maintien, une dictée ou une question lancée depuis un menu (icône, pastille) s'arrête maintenant avec le raccourci ou le menu. Le bouton « Insérer » de la fenêtre de réponse colle toujours la réponse affichée, même si tu as dicté autre chose entre-temps.

## 5.4.19

Plume plus léger : l'exe perd environ un quart de sa taille (seuls les composants audio utilisés sont embarqués). Le thème ne se recharge plus quand un autre réglage de Windows change.

## 5.4.18

Réglages protégés : si ton fichier de réglages devient illisible (erreur d'édition à la main, verrou d'un antivirus), Plume en garde une copie et te prévient, au lieu de l'écraser en silence. Dictionnaire : les règles de remplacement avec des symboles (c++, @sig) fonctionnent, et « à la ligne 3 » n'est plus coupé en deux. Le plantage éventuel est consigné avant l'arrêt de Plume (si le journal est activé). « Démarrer avec Windows » ne pointe plus jamais vers une version de développement.

## 5.4.17

Erreurs visibles : quand une dictée, un style ou l'assistant échoue, la pastille passe au rouge deux secondes et la bulle dit pourquoi (modèle retiré, clé refusée, limite de requêtes). Si le nettoyage échoue, le texte brut est inséré et la raison s'affiche. Nouveau modèle de nettoyage par défaut : GPT-OSS 120B (Groq, modèle stable), réglé pour répondre plus vite ; Qwen 3.8 reste proposé (préversion chez Groq). Les modèles retirés par leur fournisseur sont remplacés automatiquement, et « Vérifier les modèles » signale un modèle qui n'existe plus. Un vocabulaire très long ne gêne plus la transcription.

## 5.4.16

Plus de jeton GitHub : le dépôt de Plume est public, « Vérifier les mises à jour » fonctionne sans compte ni réglage. Le champ jeton disparaît d'À propos et la connexion Git du poste n'est plus lue.

## 5.4.15

Mises à jour plus sûres : une version qui ne publie pas son empreinte de contrôle n'est plus téléchargée du tout, et l'archive n'est acceptée que si elle vient de l'API GitHub. La lecture de la connexion Git ne peut plus bloquer le bouton « Vérifier les mises à jour ».

## 5.4.14

Premier appui plus rapide : la pastille est préparée au repos, même masquée. Le préchauffage réseau ne télécharge plus la liste complète des modèles à chaque écoute. Dictionnaire : il n'alourdit plus le nettoyage de la dictée (la transcription le reçoit déjà) et s'applique désormais aux styles lancés sur un texte sélectionné. « Revoir la prise en main » depuis les Réglages ouverts ne voit plus son choix de modèle écrasé.

## 5.4.13

Étoiles des modèles (transcription, nettoyage) en ambre : elles restent visibles sur le modèle sélectionné, dont le fond est violet. Bouton « Inviter un collègue » retiré des Réglages. Prise en main simplifiée : seule la clé Groq est demandée ; la clé OpenRouter est réclamée dans les Réglages, sous le modèle de nettoyage, uniquement si le modèle choisi en a besoin.

## 5.4.12

« Copier le dernier message » directement dans le menu de la pastille (clic sur la pastille), sans passer par l'icône près de l'horloge.

## 5.4.11

Styles « Email pro » et « Finaliser l'email » rendus génériques : ils ne citent plus le nom de leur auteur, et conviennent à n'importe quel utilisateur. La signature reste interdite en fin d'email. Mis à jour automatiquement si le style n'a jamais été personnalisé.

## 5.4.10

Version distribuée nettoyée : l'exe n'embarque plus le chemin du poste sur lequel il a été compilé. Guide d'installation, de mise à jour et de désinstallation ajouté sur la page du dépôt.

## 5.4.9

Mise à jour plus claire : quand une version est trouvée, le bouton devient « Installer la version X » et le message dit de cliquer dessus — inutile de redémarrer Plume toi-même.

## 5.4.8

Nouveau bouton « Vérifier les mises à jour » (ci-dessus) : il cherche la dernière version publiée sur GitHub, la télécharge, vérifie son empreinte, l'installe et relance Plume. Rien ne se passe sans clic : aucune vérification au démarrage.

## 5.4.7

Style « Email pro » révisé : les mots « erreur » et « bug » de ton brouillon sont reformulés sans perdre l'information (« un ajustement de mapping de notre côté ») · le tutoiement ou le vouvoiement de ton brouillon s'applique à tout l'email, sans mélange. Mis à jour automatiquement si le style n'a jamais été personnalisé.

## 5.4.6

Styles révisés après banc d'essai : le tutoiement ou le vouvoiement du texte est désormais conservé avec tous les modèles (GPT-4o mini l'inversait dans Corriger et les styles de ton) · « Rallonger » rallonge vraiment · « Basculer » garde « Madame Durand » · une commande vocale sans texte sélectionné produit bien le texte demandé · une salutation ne devient plus une puce · « Finaliser l'email » reformule un aveu au lieu de le supprimer. Mis à jour automatiquement pour les styles jamais personnalisés.

## 5.4.5

Prompt de dictée optimisé : dates, heures, montants et pourcentages écrits en chiffres (« 12 500 € HT », « 14 h 30 ») · un prénom ou « Bonjour Marc » en tête est isolé sur sa ligne · quand tu te reprends (« mardi, non pardon, mercredi »), seule la version corrigée est gardée · un « sujet différent » dicté devient une ligne vide · les noms propres et termes métier inconnus sont recopiés tels quels · « à la ligne » fonctionne aussi quand il suit une phrase déjà terminée. Mis à jour automatiquement si ton prompt n'a jamais été personnalisé.

## 5.4.4

Listes automatiques : quand tu énumères (« premièrement… ensuite… enfin », « la liste des courses… », « les points sont… »), la dictée est mise en liste numérotée ou à puces. Une énumération courte dans une phrase ordinaire reste une phrase. Ton prompt de dictée est mis à jour automatiquement s'il n'a jamais été personnalisé.

## 5.4.3

Correction d'un plantage rare de Plume à l'arrêt du micro (fermeture brutale de l'application, constatée le 15/09).

## 5.4.2

Confidentialité : un mot de passe copié depuis un gestionnaire de mots de passe juste avant une dictée reste exclu de l'historique du presse-papiers (Win+V) et du presse-papiers synchronisé après la restauration.

## 5.4.1

Modèles de nettoyage mis à jour : Llama 3.3 70B et Llama 3.1 8B ont été arrêtés par Groq (le nettoyage ne fonctionnait plus avec eux) et Gemini 2.0 Flash n'existe plus. Nouveaux choix : Qwen 3.8 27B (Groq, gratuit, le plus rapide), GPT-OSS 120B (Groq, gratuit), GPT-4o mini (OpenRouter).

## 5.4.0

Passage à .NET 10 (démarrage un peu plus rapide, correctifs de sécurité assurés) · le presse-papiers est restauré à l'identique après une dictée (cellules Excel, mise en forme Word, fichiers coupés) au lieu d'être réduit au texte ou à une image · préchauffage réseau allégé (seuls les services utilisés) · connexions gardées ouvertes plus longtemps entre deux dictées · pastille plus légère pendant l'écoute.

## 5.3.9

Réglages → Général → Apparence & système : choix « Sur tous les écrans » ou « Écran principal uniquement » pour la pastille flottante sur les configurations multi-écrans.

## 5.3.8

Correctifs de l'audit complet : la première dictée fonctionne désormais avec la seule clé Groq de la prise en main (nettoyage basculé sur un modèle Groq gratuit) · si un modèle est retiré par le fournisseur, le message d'erreur guide vers les Réglages · les dictées longues ne sont plus perdues sur une connexion lente (délai adapté à la durée) · correction d'un blocage rarissime quand un écran est branché/débranché pendant une dictée.

## 5.3.7

Liens directs vers les sites de création de clés API : console.groq.com/keys et openrouter.ai/keys sont maintenant cliquables dans Réglages → Général et dans la prise en main.

## 5.3.6

« Inviter un collègue » fait peau neuve : l'email présente vraiment Plume (gains concrets, prise en main) et joint directement l'installateur — brouillon Outlook prêt à envoyer (sans Outlook : email simple, sans pièce jointe).

## 5.3.5

Onglet À propos allégé : la section « À venir » est retirée — tout ce qu'elle annonçait est livré ou a été écarté. Plume est complet ; les évolutions futures se décideront à la demande.

## 5.3.4

Dette technique (aucun changement visible) : les clés de date des statistiques journalières sont désormais écrites/lues en culture invariante (jamais affectées par la locale Windows), et les analyzers .NET signalent maintenant toute nouvelle comparaison de chaînes ambiguë.

## 5.3.3

Dette technique (aucun changement visible) : les plus gros fichiers du dépôt sont découpés par responsabilité — DictationController en classes partielles par flux, Réglages en un onglet par UserControl. Lisibilité et rapidité de maintenance améliorées, comportement strictement identique.

## 5.3.2

Fiabilité : Échap annule désormais aussi l'application d'un style écrit (plus de spinner bloqué si le réseau rame), et deux dictées très rapprochées ne peuvent plus emmêler la restauration du presse-papiers.

## 5.3.1

Première dictée après une pause plus rapide : la connexion au service de nettoyage est désormais préchauffée comme celle de la transcription (~0,5 s de gagnée).

## 5.3.0

Double-clic sur la pastille = dictée au clavier libre : l'écoute démarre sans toucher au clavier, un clic sur la pastille l'arrête, et le texte s'insère là où était ton curseur (le focus n'est jamais volé). Le menu des styles s'ouvre désormais après le délai de double-clic (~0,5 s).

## 5.2.4

Fiabilité : plus de blocage possible sur une annulation suivie d'une relance rapide, micro qui ne lève plus jamais d'exception, écritures de la configuration et des statistiques désormais atomiques (jamais de fichier corrompu en cas de coupure). Retentatives automatiques si le presse-papiers est momentanément occupé. Dictée utilisable avec une seule clé Groq (plus besoin d'OpenRouter si tout tourne dessus). Pastille et menu des styles bien placés sur les écrans à échelle d'affichage différente. Éditeur de styles : les modifications sont désormais enregistrées automatiquement. Onglet Dictionnaire redessiné : vocabulaire en jetons, règles de remplacement en lignes claires, suppression d'un clic.

## 5.2.3

Assistant de prise en main au premier lancement : colle ta clé Groq, teste ton micro et réussis ta première dictée en 3 étapes guidées. À revoir quand tu veux via À propos → « Revoir la prise en main ».

## 5.2.2

Plume s'installe désormais en un double-clic : installateur PlumeSetup à partager aux collègues (raccourci menu Démarrer, désinstallation propre, installation automatique du composant .NET 8 s'il manque).

## 5.2.1

Robustesse : message clair si le presse-papiers est occupé pendant une dictée (le texte reste récupérable via « Copier le dernier texte »), détection propre d'un micro débranché en cours d'écoute, garde-fous supplémentaires contre les blocages en cas d'erreur imprévue.

## 5.2.0

Allègement mémoire : l'icône de la barre des tâches n'utilise plus Windows Forms (15 à 25 Mo économisés, démarrage plus rapide), logo décodé à la taille utile, mémoire rendue plus vite au système, historique de l'assistant borné aux 20 derniers échanges.

## 5.1.16

Retrait de « Réviser la dernière dictée » et « En tirer une leçon » (menu tray, règles apprises) : fonctionnalité qui ne correspondait pas à un usage réel.

## 5.1.13

Confidentialité : les clés API sont désormais chiffrées sur disque (DPAPI, migration automatique) ; nouveau journal de diagnostic optionnel (Général → Diagnostic, désactivé par défaut) pour aider au support sans jamais tracer le texte dicté ni les clés.

## 5.1.12

Pastille multi-écrans : une pastille sur chaque écran connecté, synchronisées, clic et menu des styles depuis n'importe laquelle ; plus jamais de pastille perdue après un débranchement/rebranchement d'écran.

## 5.1.11

Commandes vocales de saut de ligne : dicte « à la ligne » ou « nouveau paragraphe » pour un vrai retour à la ligne (désactivable dans Dictionnaire) ; le champ « Vers » des règles perso accepte désormais le multi-ligne (signatures).

## 5.1.10

Bouton « Copier » de la fenêtre de réponse fiabilisé : nouvelles tentatives si le presse-papiers est occupé + retour visuel (« Copié ✓ » ou « Échec de la copie »), plus jamais d'échec silencieux.

## 5.1.9

Styles email : le modèle ne recopie plus la signature Outlook présente dans le fil (elle est ajoutée automatiquement à l'envoi).

## 5.1.8

« Démarrer avec Windows » fiabilisé : l'entrée est réparée automatiquement à chaque lancement et pointe toujours vers l'exe installé (jamais un chemin OneDrive).

## 5.1.7

Nouveaux styles par défaut à l'installation : Commande vocale, Affiner, Email pro (fenêtre), Ton plus professionnel, Basculer tutoiement/vouvoiement, Finaliser l'email.

## 5.1.6

Styles intégrés adaptés à Llama 3.3 : sortie en texte brut garantie (jamais de ** ou # collés dans le document). Prompts jamais personnalisés mis à jour automatiquement.

## 5.1.5

Copie riche depuis la fenêtre de réponse : le gras et les listes sont conservés au collage dans Outlook/Word.

## 5.1.4

Option par style « Résultat dans une fenêtre » : le résultat s'ouvre dans une fenêtre (Copier / Insérer) au lieu de remplacer la sélection — idéal pour un style « Email pro » nourri de tout l'historique.

## 5.1.3

Sons discrets de début et fin d'écoute (Général → Sons, désactivés par défaut).

## 5.1.2

Reconnexion à Groq préchauffée à chaque dictée (pas seulement au démarrage) : moins de latence après une pause.

## 5.1.1

Les barres vertes de la pastille bougent désormais selon le niveau de ta voix pendant l'écoute.

## 5.1.0

Refonte design sombre (barre de titre, ascenseur, réglages réorganisés) ; la pastille intègre l'écoute et le traitement (plus de popup) et reste toujours au premier plan ; statistiques dans la sidebar (Sem/Mois/Tot).

## 5.0.1

Retour visuel instantané à l'appui du raccourci · prompts de dictée durcis (tutoiement/vouvoiement, vocabulaire) · presse-papiers (images, fichiers) préservé pendant une dictée · dictée exclue de l'historique du presse-papiers Windows

## 4.5

Assistant vocal : réponses mises en forme (gras, listes…) et bouton « Coller la réponse » pour l'insérer dans ton document

## 4.4

Assistant vocal : pose une question à la voix (Ctrl+Alt+A par défaut), lis la réponse dans une fenêtre, avec dialogue de suivi

## 4.3

Profil restreint à une application (Outlook, Teams, navigateur) · créativité du nettoyage réglable par profil · durée d'écoute max configurable + son à la coupure

## 4.2

Profils indépendants : chaque profil a son type (Assistant vocal, Commande écrite ou Commande vocale), son raccourci et un interrupteur Activé/Désactivé

## 4.0

Reformuler la sélection : sélectionne un texte, presse le raccourci d'un profil « Commande écrite », Plume le réécrit selon ce style Commande vocale : sélectionne un texte, presse le raccourci d'un profil « Commande vocale », dicte ton instruction (« mets en liste »…), Plume l'applique et remplace la sélection

## 3.5.3

« Copier le dernier message » dans le menu de la barre des tâches · vérification d'un modèle Groq plus récent

## 3.5

Mode sombre (suit Windows) · overlay épuré · enregistrement auto · statistiques · raccourci par profil · démarrage auto

## 3.0

Profils de style · prompt de nettoyage éditable

## 2.5

Refonte visuelle · sélecteur de modèles (prix & fiabilité) · onglet À propos · fenêtre unique

## 2.0

Dictionnaire personnel · maintien enfoncé · choix du micro

## 1.0

Dictée Alt+Espace → transcription → nettoyage → insertion
