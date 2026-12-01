# Comparaison des builds

Fermer Unity et double-cliquer sur **LancerComparaison.cmd**. Le programme genere les builds absents, lance Windows puis Android emule et ouvre le rapport HTML. Laisser les fenetres actives et fermer les applications lourdes pendant la mesure.

Unity **6000.4.2f1** avec les modules Android et OpenJDK permet de preparer les composants manquants. Le premier lancement peut necessiter Internet, plusieurs Go de disque et l'acceptation des licences Google. L'emulateur requiert l'acceleration materielle du PC. Android Studio et Meta XR Simulator ne sont pas necessaires.

Le scenario utilise une camera 1280 x 720 et trois passages par configuration : 15 secondes d'echauffement puis 20 secondes mesurees, avec 40 coupes de fruits et 7 bombes par passage. Android dispose aussi de 30 secondes de stabilisation avant le scenario. Les FPS sont chronometres sans requetes de mesure GPU. Le rapport contient les temps par image, captures et conditions d'execution.

Les trois profils Android sont **limite** (2 processeurs virtuels, 2 Go), **intermediaire** (3 processeurs, 3 Go) et **renforce** (4 processeurs, 4 Go). Ils utilisent le meme APK et le GPU du PC. Ils ne reproduisent pas les performances de vrais telephones bas, milieu ou haut de gamme.

Les fichiers sont generes dans **Resultats/date-identifiant** et sont exclus de Git. Aucun resultat preenregistre n'est fourni. Windows utilise les effets PCVR ; Android emule utilise les effets Quest. Les API, ressources disponibles, limites FPS et couts d'emulation different : les mesures ne predisent pas les performances d'un Quest reel.

Options PowerShell :

```powershell
powershell -ExecutionPolicy Bypass -File .\Comparer.ps1 -SdkPath "D:\Android\Sdk"
```

`-AvdName NOM` choisit l'appareil virtuel ; `-SansOuvrir` conserve le rapport sans ouvrir le navigateur ; `-GarderEmulateur` laisse l'emulateur ouvert apres la mesure.
