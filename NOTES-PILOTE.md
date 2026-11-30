# Notes du pilote : scène « Ile »

Unity 6000.6.11f1, URP 17.6, Input System seul, `com.unity.pipeline` 1.0.1, Unity CLI 1.1.0.
Tout a été piloté depuis Claude Code, avec l'éditeur ouvert, via le CLI `unity` et le package Pipeline.

## Résultat

| Élément | Où |
|---|---|
| Scène | `Assets/Scenes/Ile.unity` (placée en tête des Build Settings) |
| Scripts runtime | `Assets/Scripts/OrbitCamera.cs`, `Assets/Scripts/OceanWaves.cs` |
| Matériaux (URP/Lit, couleurs unies, + ciel `Skybox/Procedural`) | `Assets/Materials/` (12) |
| Maillages low-poly générés par code | `Assets/Models/` (9) : dossier ajouté, car les maillages doivent être des assets pour que les prefabs les référencent |
| Prefabs | `Assets/Prefabs/` : `Palmier`, `Cabane`, `Rocher_A/B/C` |
| Générateur (éditeur, hors `Assets/`, non compilé dans le jeu) | `AgentScripts/BuildIle.cs` : relance-le pour régénérer toute la scène |
| Sondes de vérification Play mode | `AgentScripts/ProbePlay.cs`, `AgentScripts/ProbeInput.cs` |
| Captures | `Screenshots/ile_edit.png` (mode édition), `Screenshots/ile_play.png` (Play mode) |

Choix compatibles WebGL et légers :
- aucun shader personnalisé, aucune compute, aucun post-process ;
- vagues animées sur le CPU : un disque de 180 m, 72×72 cellules (~21 600 sommets). Au-delà, un grand plan statique va jusqu'au brouillard ;
- lumière 100 % temps réel (pas de bake), ambiance en Trilight, brouillard linéaire de 70 à 320 m ;
- ombres douces sur un seul soleil, distance d'ombre portée à 90 m dans `PC_RPAsset` et `Mobile_RPAsset`.

## Commandes `unity` utilisées

```bash
unity --version
unity status [--format json] [--until-ready --project-path <projet>]
unity skill install claude-code --skill unity-pipeline
unity editors info 6000.6.11f1 / unity editors path 6000.6.11f1     # vérifier le module WebGL
unity command console status                                          # curseur + 0 erreur après chaque étape
unity command console get --since <curseur> --level warning|error
unity command editor status
unity command editor set_auto_tick [--enabled true|false]
unity command script recompile / script recompile_status
unity command script run --file AgentScripts/BuildIle.cs --dry-run true
unity command script run --file AgentScripts/BuildIle.cs --entry BuildIle.All --timeout 180
unity command script eval --file AgentScripts/<sonde>.cs [-- --timeout 30000]
unity command capture game_view --output-path Screenshots/<nom>.png [-- --source screen]
unity command editor.playmode set_run_in_background [-- --enabled false]
unity command editor.playmode start / stop
unity command job wait -- --condition '{"member":"UnityEngine.Time.frameCount","op":"changed"}' --timeout 10
```

Toutes les commandes `unity command` ont reçu `--caller plugin --skill unity-pipeline`.

## Vérifications faites

- Console : 0 erreur de compilation après les scripts, après chaque génération de la scène et après le Play mode.
- Play mode : `job wait` sur `Time.frameCount` a répondu `met: true`, donc le jeu avance bien et n'est pas figé.
- Vagues : la hauteur d'un sommet change entre deux instants (0,117 → 0,098).
- Caméra : elle tourne seule (la position change sur 30 images).
- Entrées souris simulées avec l'Input System (`QueueStateEvent`) :
  - la molette zoome (42 → 36) ;
  - le glisser modifie le pitch, borné à 6° minimum ;
  - avec des valeurs forcées extrêmes, la distance reste bornée à 70 et la caméra à y = 8,8, au-dessus de l'eau.
- Paramètres remis en état : Play mode arrêté, `runInBackground` remis à la valeur du projet, auto-tick désactivé, scène sauvegardée (non modifiée).

## Difficultés rencontrées

1. **Asset de package modifié par erreur.** `AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset")` renvoie aussi l'asset URP par défaut du package, que j'ai donc modifié (shadowDistance). Unity a émis un avertissement « immutable packages ». J'ai remis la valeur à 50, celle par défaut d'URP, que je suppose être la valeur d'origine. La recherche est maintenant limitée à `new[] { "Assets" }`.
   → Règle : toujours limiter les recherches d'assets à `Assets/`.
2. **Guillemets mangés par PowerShell 5.1.** Passer du C# ou du JSON contenant des `"` en argument d'un exécutable natif échoue (erreurs de compilation absurdes). Solutions : du C# dans un fichier (`script eval --file`), et le shell Bash pour les conditions JSON de `job wait`.
3. **Eau cyan saturé.** Avec une smoothness à 0,75 et les reflets d'environnement coupés, URP ajoute une couleur glossy ambiante qui sature aux angles rasants. Corrigé en passant la smoothness à 0,35 et en fonçant le bleu. Ce problème n'a été visible que sur la capture : sans retour visuel, il serait passé inaperçu.
4. **Rochers en « galettes ».** Trop enfoncés et trop petits, corrigé après une deuxième capture. Le réglage esthétique a demandé 3 générations.
5. La limite sable/herbe garde un aspect en dents de scie, dû au classement par triangle. C'est acceptable en low-poly ; un classement par sommet ou une bande de transition l'adoucirait.

## Ce qui a bien marché

- **`script run` sur un générateur hors `Assets/`** : environ 1 s par itération, sans rechargement de domaine. La scène est entièrement reproductible depuis un seul fichier.
- **`capture game_view`** : indispensable pour juger le rendu, et c'est ce qui a révélé les problèmes 3 et 4.
- **`console status` avec un curseur** : il suffit de lire uniquement ses propres entrées, sans jamais vider la console de l'utilisateur.
- **`job wait` sur `frameCount`** : une preuve fiable que le Play mode tourne vraiment.
- **`script eval` avec `await Wait.Until(...)`** : permet de mesurer des valeurs dans le jeu en cours et d'injecter des entrées Input System, sans ajouter de logs au code du projet.

## À prévoir pour qu'un agent fasse ce travail sans supervision

1. **Session Windows déverrouillée et éditeur ouvert**, ou bien un éditeur en batchmode avec Pipeline. Une capture `--source screen` sur une session verrouillée renvoie une image unie : utiliser alors `--source camera`.
2. **Un point de restauration.** Le projet n'est pas sous Git : faire `git init` et un commit avant de commencer, pour pouvoir annuler en un `git reset`.
3. **Shell par défaut Bash, ou scripts en fichiers**, pour éviter le problème de quoting de PowerShell 5.1.
4. **Garde-fous automatiques** : refuser toute écriture hors `Assets/` et `ProjectSettings/`, et traiter l'avertissement « immutable packages » comme une erreur bloquante.
5. **Critères d'acceptation visuels mesurables** : par exemple « la couleur moyenne de l'eau n'est pas saturée » ou « les objets dépassent du sol de X m ». Sinon, seul un regard humain ou un modèle de vision attrape les défauts esthétiques. Prévoir 2 à 3 boucles capture → correction.
6. **Un test de build WebGL en CI** : `unity build` vers WebGL avec un budget de taille et de temps de chargement. Ce build n'a pas été lancé dans ce pilote : le module WebGL est installé, mais changer de plateforme réimporte le projet.
7. **Des tests Play mode versionnés.** Transformer `ProbePlay.cs` et `ProbeInput.cs` en tests du Test Runner, lancés par `unity command test run --mode playmode`, pour que la vérification se rejoue sans agent.

---

# Étape 2 : Git, build WebGL et GitHub Pages

## Résultat

| | |
|---|---|
| Commits sur `main` | `cc5a897` « Pilote : scène Ile », `de99d2e` « Build WebGL », puis ce complément aux notes |
| Dépôt distant | https://github.com/Keewee-IA-Corp/ile-unity (public), poussé sans demande d'authentification (Git Credential Manager avait déjà un jeton) |
| Script de build | `Assets/Editor/WebGLBuild.cs` (menu *Build > WebGL (GitHub Pages)*, ou `WebGLBuild.Build` en batch) |
| Sortie | `docs/index.html`, `docs/Build/`, `docs/TemplateData/`, `docs/.nojekyll` |
| **Durée du build** | **270 s** selon le BuildReport d'Unity ; **~290 s** en temps réel, bascule de plateforme comprise (premier build WebGL, cache vide) |
| **Taille de `docs/`** | **13,2 Mo** (13 175 180 octets) : `.wasm` 9,0 Mo, `.data` 3,4 Mo, `framework.js` 73 Ko, `loader.js` 48 Ko (tout en gzip) |
| Console | 0 erreur, 0 avertissement pendant le build |

## Choix de compression : Gzip + Decompression Fallback

GitHub Pages ne renvoie pas `Content-Encoding: gzip` pour des fichiers déjà compressés. Avec la compression « native » d'Unity, le navigateur recevrait donc du gzip brut et le chargement échouerait. Deux options marchent :

- **Disabled** : fichiers non compressés, ~3 fois plus gros sur le disque et dans le dépôt Git. Le chargement ne dépend que de la compression à la volée de GitHub, qui n'est pas garantie pour le `.data` (servi en `application/octet-stream`).
- **Gzip + Decompression Fallback (retenu)** : fichiers `.unityweb` compressés, et le loader les décompresse lui-même en JavaScript si le serveur n'envoie pas l'en-tête. Le téléchargement et le dépôt restent petits, et ça fonctionne sur n'importe quel hébergeur statique. Le coût est une décompression JS un peu plus lente au démarrage, négligeable ici.
  Brotli + fallback compresse mieux, mais sa décompression en JS est nettement plus lente : Gzip est le meilleur compromis.

Réglages appliqués par le script : `compressionFormat = Gzip`, `decompressionFallback = true`, `nameFilesAsHashes = false`, `dataCaching = true`, `productName = "Ile"`.

## Difficultés rencontrées

1. **`unity build` refuse `--execute-method` quand l'éditeur a le projet ouvert** (« a build through the open Editor takes only a target and an output path »). De plus, la cible WebGL *exige* un `--execute-method` ou un Build Profile. Il fallait donc soit fermer l'éditeur de l'utilisateur, soit lancer le build dans l'éditeur ouvert.
   → Solution : `unity command script run --detach --file AgentScripts/RunWebGLBuild.cs --entry RunWebGLBuild.Go -- --timeout 3000`, puis `unity job wait <id>`. Le build bloque le thread principal pendant ~5 min : pendant ce temps, `editor status` ne répond pas.
2. **Fichiers modifiés par le build lui-même** : URP réécrit le *shader prefiltering* dans `Mobile_RPAsset`, `UniversalRenderPipelineGlobalSettings` et `GraphicsSettings`. C'est normal ; ces fichiers ont été commités avec le build.
3. **Dossier `Data/Plugins` créé à la racine** (sortie intermédiaire de Burst pour wasm, ~290 Ko) : ajouté au `.gitignore`.
4. **Test local du build non fait** : le lancement d'un serveur HTTP local a été bloqué par la sécurité de la session (ma commande d'arrêt du serveur était trop large). J'ai seulement vérifié la cohérence des fichiers (en-tête gzip `1f 8b`, chemins dans `index.html`). `unity build run` aurait servi le build en local, mais il ne connaît que les builds lancés par `unity build`.
5. **GitHub Pages n'est pas activé** sur le dépôt (`has_pages: false`) et le CLI `gh` n'est pas installé : l'activation reste manuelle.
6. Avertissements CRLF de Git à chaque `add` (`core.autocrlf=true` global). Ils sont sans conséquence ; un `.gitattributes` permettrait de figer les fins de ligne.

## Pistes pour alléger le build (13 Mo → probablement < 8 Mo)

- `managedStrippingLevel` à *High* et IL2CPP *Optimize Size* ; *Exceptions = None* en release.
- Le `.data` (3,4 Mo) est surtout composé de shaders URP : désactiver les fonctionnalités URP inutilisées (SSAO, decals, Forward+, HDR) dans l'asset utilisé par WebGL, et utiliser un seul niveau de qualité.
- Retirer les modules et packages inutilisés (2D, Physics2D, Terrain, Vehicles, Cloth, Video, XR, Multiplayer…).

## Pour un agent sans supervision (complément)

- Prévoir soit un **éditeur fermé** (build en batch avec `unity build --execute-method`, plus simple et plus fiable), soit l'approche `script run --detach` + `job wait` documentée ci-dessus.
- Installer **`gh`** (ou fournir un jeton avec le droit *Pages*) pour activer Pages et vérifier le déploiement (`gh api repos/<org>/<repo>/pages`) sans intervention humaine.
- Ajouter un **smoke test du build** : un serveur statique local puis un navigateur headless qui attend que `createUnityInstance` se résolve et prend une capture.
- Suivre la taille de `docs/` à chaque commit (budget en Mo) : un build WebGL commité dans Git alourdit l'historique à chaque version. À terme, mieux vaut un déploiement par GitHub Actions (artefact Pages) qu'un `docs/` versionné.
