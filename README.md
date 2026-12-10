<div align="center">

<img src="Assets/TechnUSB-Windows.png" alt="TechnUSB icon" width="96" height="96">

# TechnUSB for Windows

**Inspect, benchmark, diagnose and safely format USB drives on Windows.**<br>
**Inspecter, mesurer, diagnostiquer et formater en sécurité vos supports USB sous Windows.**

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20x64-0f62fe)
![.NET](https://img.shields.io/badge/.NET-10-512bd4)
![UI](https://img.shields.io/badge/UI-WPF-0f62fe)
![Version](https://img.shields.io/badge/version-1.1.0-2b2f36)
![Language](https://img.shields.io/badge/UI%20language-French-2b2f36)

[English](#english) · [Français](#français)

**[Download the latest version · Télécharger la dernière version](https://github.com/technapa/TechnUSB/releases/latest)**

</div>

<p align="center">
  <img src="docs/screenshots/details.png" alt="TechnUSB – drive details / informations du disque" width="49%">
  <img src="docs/screenshots/operations.png" alt="TechnUSB – diagnostic, speed test and formatting / diagnostic, test de vitesse et formatage" width="49%">
</p>

---

## English

### Overview

TechnUSB is a native C# / WPF port of the TechnUSB macOS (SwiftUI) application. It lists the external drives plugged into a Windows PC, shows their hardware details (bus, USB VID/PID, negotiated USB speed, serial, capacity…), measures their real sequential throughput, runs a read-only health diagnostic and can reformat an external drive — with several independent safety checks so that an internal or system disk can never be erased by mistake.

The user interface is in French and follows the TN v2 "TN Bibliothèque" design system (light theme by default, optional dark theme, configurable accent colors). The macOS project is kept separately and is not affected by this port.

### Highlights

- **Hardware details** – volume name, mount point, file system, Windows volume path, physical disk and partition, total / free capacity, media size, logical sector size, bus / protocol, manufacturer, model, serial number, firmware revision, removable / external / writable / system flags, USB VID/PID and negotiated USB speed (when the hub driver exposes them).
- **Filters** – USB flash drives, USB disks / SSDs, other drives, internal disks (hidden by default) and individually hidden drives. Search box and "External drives | All disks" segmented control.
- **Speed test** – sequential write then read over 256 MiB, 1 GiB or 4 GiB, using unbuffered Win32 I/O (no Windows cache) and write-through writes. Results in decimal MB/s.
- **Diagnostic** – read-only CHKDSK, 400 random 4 KiB writes then 400 random 4 KiB reads inside a 64 MiB temporary file, then a 256 MiB throughput pass. Copyable report.
- **Safe formatting** – full wipe of an external disk to GPT with a single FAT32, exFAT or NTFS volume, behind typed confirmation, UAC elevation and a second identity check in the elevated process.
- **Live refresh** – the drive list refreshes every 10 seconds; the **Refresh** button forces an immediate scan.
- **Convenience** – copy all information to the clipboard, open the volume in File Explorer, hide a drive permanently.

### Safety model for formatting

Formatting erases **every partition of the physical disk**, not only the selected volume, and cannot be cancelled once started. TechnUSB therefore stacks several guards:

| Step | Check |
|---|---|
| In the app | Formatting is only offered for drives on a USB, SD, MMC or IEEE 1394 bus. Boot, system, internal, unknown, offline and read-only disks are refused. |
| Confirmation | The user must type `EFFACER N` (N = disk number) before anything happens. |
| Elevation | The destructive step runs in a separate PowerShell process (`Scripts/Format.ps1`) through a UAC prompt. |
| Re-validation | The elevated process checks again the disk's unique ID, size, serial number and bus, and refuses if anything changed. |
| Extra refusals | Disks holding a boot / system partition or a Windows page file are refused, even if external. |
| After wipe | The disk identity is checked once more after `Clear-Disk`, before the GPT table and the new partition are created. |

Volume label limits: 11 characters for FAT32, 15 for exFAT, 32 for NTFS. FAT32 is limited to disks of 32 GiB or less. Thunderbolt enclosures that present themselves as NVMe are intentionally excluded from formatting, because they cannot be reliably identified as external.

### Requirements

- Windows 10 or Windows 11, x64.
- To run the portable build: nothing else (the .NET runtime is bundled).
- To build from source: .NET 10 SDK with the Windows Desktop components.

### Getting started

1. Download `TechnUSB-<version>-Windows-x64.zip` from the [latest release](https://github.com/technapa/TechnUSB/releases/latest) and extract it into a folder.
2. Double-click **TechnUSB.exe**. Keep the `Scripts` folder next to the executable: inventory and formatting rely on it.
3. Plug in a USB drive and select it in the left sidebar.

The executable is not digitally signed, so Windows SmartScreen may show a warning on first launch. To install TechnUSB on another PC, copy the extracted folder or the zip archive. You can also build the portable version yourself (see below): it is written to `dist\TechnUSB`.

### Settings and stored data

| File | Content |
|---|---|
| `%LOCALAPPDATA%\TechnUSB\settings.json` | Light / dark theme, contrast colors (accent, text on accent, banner), window size and position. |
| `%LOCALAPPDATA%\TechnUSB\preferences.json` | Drives you chose to hide. |

Contrast colors are set in **Settings** (gear icon) as `#RRGGBB`; an empty field means "theme color". Text on colored areas automatically switches to black or white to stay readable. Windows reopen at their last size and position.

### Build from source

```powershell
.\build.ps1             # Release build -> bin\Release\net10.0-windows\TechnUSB.exe
.\build.ps1 -Portable   # self-contained build -> dist\TechnUSB\TechnUSB.exe (native .NET DLLs stay next to the exe)
```

### Tests

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' run --project Tests\TechnUSB.Tests.csproj -c Release
.\Tests\FormatGuard.Tests.ps1
.\bin\Release\net10.0-windows\TechnUSB.exe --smoke-test
```

- `Tests\TechnUSB.Tests.csproj` – USB descriptor decoding, Windows drive detection and temporary-file I/O (throughput, latency, cancellation, cleanup).
- `Tests\FormatGuard.Tests.ps1` – formatting guards of `Scripts\Format.ps1` in validation-only mode (nothing is written).
- `--smoke-test` – starts the real UI, selects an internal volume without running any operation, then writes two screenshots and a JSON summary to `%TEMP%\TechnUSB-smoke-test`.
- `Tests\Release.Tests.ps1` – after `.\build.ps1 -Portable`: package content (no elevated script shipped as a file, licence, product name and version) and build pipeline rules (actions pinned to a commit, read-only, no signing step or secret).

### Project structure

| Path | Role |
|---|---|
| `App.xaml`, `App.xaml.cs` | Application entry point, global styles and themes. |
| `MainWindow.xaml(.cs)` | Main window: sidebar, drive details, diagnostic, speed test, formatting. |
| `SettingsWindow.xaml(.cs)` | Theme and contrast-color settings. |
| `AppSettings.cs` | Settings persistence and window placement. |
| `StorageService.cs` | Drive inventory, CHKDSK, formatting orchestration. |
| `UsbInfoService.cs` | USB hub queries (VID/PID, negotiated speed). |
| `BenchmarkService.cs` | Unbuffered sequential and random I/O measurements. |
| `Models.cs` | Data models. |
| `Scripts\Inventory.ps1`, `Scripts\Format.ps1` | PowerShell inventory and elevated formatting. |
| `Assets\` | Application icon and its generator (`make_icon.py`, Python + Pillow). |
| `Tests\` | C# and PowerShell tests. |
| `.github\workflows\build.yml` | Build and tests on GitHub Actions; keeps the unsigned portable package as a build artifact. |

### Limitations

- APFS is specific to the Mac version; NTFS replaces it here. FAT32 does not allow the 4 GiB test.
- Only local volumes with a drive letter and a physical disk are listed. A disk without partition or letter must first be prepared in Disk Management.
- USB information is never guessed from the product name. Some drivers refuse hub queries: the app then shows "Non disponible" (not available). SuperSpeedPlus is shown as "10 Gbit/s or more" without inventing a 10 / 20 Gbit/s distinction.
- Low throughput may come from the drive itself and does not prove a cable problem. Tests measure performance, not full real capacity nor SMART health.
- CHKDSK needs administrator rights: the diagnostic asks for them (UAC prompt) for the CHKDSK step only. If you decline, the diagnostic continues without CHKDSK and says so. Do not run the whole of TechnUSB as administrator: it is never needed, and a notice appears in the status bar if you do. TechnUSB never adds a CHKDSK repair option and never schedules a repair at reboot. A refused CHKDSK check is never reported as "healthy".
- Temporary test files are opened exclusively and deleted by Windows when their handle closes, including after cancellation.

### Validation status

Verified on the development machine: build, internal-disk detection and UI, unbuffered I/O, cancellation and cleanup. Verified by hand on a real USB drive: formatting in FAT32, exFAT and NTFS, the CHKDSK diagnostic (Windows confirmation accepted and refused) and the **Ouvrir dans l’Explorateur** (open in Explorer) button. Still to check by hand: the « Demande expirée » (request expired) message when the Windows confirmation is answered after more than 2 minutes. The executable is not digitally signed.

### Security

To report a vulnerability privately, see the [security policy](SECURITY.md). Please do not open a public issue.

### License

TechnUSB is released under the [MIT License](LICENSE).

### Technical references

- [IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/usbioctl/ni-usbioctl-ioctl_usb_get_node_connection_information_ex) (USB speed queries)
- [USB_NODE_CONNECTION_INFORMATION_EX_V2](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/usbioctl/ns-usbioctl-_usb_node_connection_information_ex_v2) (SuperSpeed flags)

The native structures match the headers of the installed Windows SDK.

---

## Français

### Présentation

TechnUSB est un portage natif C# / WPF de l'application TechnUSB pour macOS (SwiftUI). Elle liste les supports externes branchés sur un PC Windows, affiche leurs informations matérielles (bus, VID/PID USB, vitesse USB négociée, numéro de série, capacité…), mesure leur débit séquentiel réel, lance un diagnostic en lecture seule et peut reformater un disque externe — avec plusieurs vérifications indépendantes pour qu'un disque interne ou système ne puisse jamais être effacé par erreur.

L'interface est en français et suit la charte TN v2 « TN Bibliothèque » (thème clair par défaut, thème sombre au choix, couleurs de contraste réglables). Le projet macOS est conservé à part et n'est pas modifié par ce portage.

### Points forts

- **Informations matérielles** – nom du volume, point de montage, système de fichiers, chemin de volume Windows, disque physique et partition, capacité totale / libre, taille du média, secteur logique, bus / protocole, fabricant, modèle, numéro de série, révision du micrologiciel, indicateurs amovible / externe / inscriptible / système, VID/PID et vitesse USB négociée (lorsque le pilote du hub les expose).
- **Filtres** – clés USB, disques / SSD USB, autres disques, disques internes (masqués par défaut) et supports masqués individuellement. Champ de recherche et contrôle segmenté « Supports externes | Tous les disques ».
- **Test de vitesse** – écriture puis lecture séquentielles sur 256 Mio, 1 Gio ou 4 Gio, en accès Win32 sans cache Windows et écritures synchrones. Résultats en Mo/s décimaux.
- **Diagnostic** – CHKDSK en lecture seule, 400 écritures puis 400 lectures aléatoires de 4 Kio dans un fichier temporaire de 64 Mio, puis un passage de débit sur 256 Mio. Rapport copiable.
- **Formatage sécurisé** – effacement complet d'un disque externe en GPT avec un seul volume FAT32, exFAT ou NTFS, derrière une confirmation saisie, une élévation UAC et une seconde vérification d'identité dans le processus administrateur.
- **Actualisation en direct** – la liste se met à jour toutes les 10 secondes ; le bouton **Actualiser** force une détection immédiate.
- **Pratique** – copie de toutes les informations dans le presse-papiers, ouverture du volume dans l'Explorateur, masquage durable d'un support.

### Protections du formatage

Le formatage efface **toutes les partitions du disque physique**, pas seulement le volume sélectionné, et ne peut plus être annulé une fois lancé. TechnUSB empile donc plusieurs garde-fous :

| Étape | Vérification |
|---|---|
| Dans l'application | Le formatage n'est proposé que pour les disques sur bus USB, SD, MMC ou IEEE 1394. Disques de démarrage, système, internes, inconnus, hors ligne ou en lecture seule refusés. |
| Confirmation | L'utilisateur doit saisir `EFFACER N` (N = numéro du disque) avant toute action. |
| Élévation | L'étape destructive s'exécute dans un processus PowerShell séparé (`Scripts/Format.ps1`) via une invite UAC. |
| Nouvelle validation | Le processus administrateur revérifie l'identifiant unique, la taille, le numéro de série et le bus du disque, et refuse si quelque chose a changé. |
| Refus supplémentaires | Les disques portant une partition de démarrage / système ou un fichier d'échange Windows sont refusés, même externes. |
| Après effacement | L'identité du disque est contrôlée une dernière fois après `Clear-Disk`, avant la création de la table GPT et de la nouvelle partition. |

Longueur maximale du nom de volume : 11 caractères en FAT32, 15 en exFAT, 32 en NTFS. FAT32 est limité aux disques de 32 Gio maximum. Les boîtiers Thunderbolt exposés comme NVMe sont volontairement exclus du formatage, faute d'identification externe fiable.

### Configuration requise

- Windows 10 ou Windows 11, x64.
- Pour la version portable : rien d'autre (le runtime .NET est inclus).
- Pour compiler : SDK .NET 10 avec les composants Windows Desktop.

### Démarrer

1. Télécharger `TechnUSB-<version>-Windows-x64.zip` depuis la [dernière release](https://github.com/technapa/TechnUSB/releases/latest) et l'extraire dans un dossier.
2. Double-cliquer sur **TechnUSB.exe**. Conserver le dossier `Scripts` à côté de l'exécutable : l'inventaire et le formatage en dépendent.
3. Brancher un support USB puis le sélectionner dans la barre latérale.

L'exécutable n'est pas signé numériquement : Windows SmartScreen peut afficher un avertissement au premier lancement. Pour installer TechnUSB sur un autre PC, copier le dossier extrait ou l'archive zip. Vous pouvez aussi compiler vous-même la version portable (voir ci-dessous) : elle est créée dans `dist\TechnUSB`.

### Réglages et données enregistrées

| Fichier | Contenu |
|---|---|
| `%LOCALAPPDATA%\TechnUSB\settings.json` | Thème clair / sombre, couleurs de contraste (accent, texte sur l'accent, bandeau), taille et position des fenêtres. |
| `%LOCALAPPDATA%\TechnUSB\preferences.json` | Supports que vous avez masqués. |

Les couleurs de contraste se règlent dans les **Paramètres** (icône d'engrenage) au format `#RRGGBB` ; un champ vide signifie « couleur du thème ». Le texte sur les zones colorées passe automatiquement en noir ou en blanc pour rester lisible. Les fenêtres rouvrent à leur dernière taille et position.

### Compiler

```powershell
.\build.ps1             # compilation Release -> bin\Release\net10.0-windows\TechnUSB.exe
.\build.ps1 -Portable   # version autonome -> dist\TechnUSB\TechnUSB.exe (les DLL natives .NET restent à côté de l'exe)
```

### Tests

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' run --project Tests\TechnUSB.Tests.csproj -c Release
.\Tests\FormatGuard.Tests.ps1
.\bin\Release\net10.0-windows\TechnUSB.exe --smoke-test
```

- `Tests\TechnUSB.Tests.csproj` – décodage des descripteurs USB, détection Windows des disques et E/S sur fichier temporaire (débit, latence, annulation, nettoyage).
- `Tests\FormatGuard.Tests.ps1` – protections de `Scripts\Format.ps1` en mode validation seule (rien n'est écrit).
- `--smoke-test` – démarre la vraie interface, sélectionne un volume interne sans lancer d'opération, puis écrit deux captures et un résumé JSON dans `%TEMP%\TechnUSB-smoke-test`.
- `Tests\Release.Tests.ps1` – après `.\build.ps1 -Portable` : contenu du paquet (aucun script élevé livré en fichier, licence, nom et version du produit) et règles de la compilation automatique (actions épinglées sur un commit, lecture seule, ni signature ni secret).

### Structure du projet

| Chemin | Rôle |
|---|---|
| `App.xaml`, `App.xaml.cs` | Point d'entrée, styles globaux et thèmes. |
| `MainWindow.xaml(.cs)` | Fenêtre principale : barre latérale, informations, diagnostic, test de vitesse, formatage. |
| `SettingsWindow.xaml(.cs)` | Réglages du thème et des couleurs de contraste. |
| `AppSettings.cs` | Enregistrement des réglages et de la position des fenêtres. |
| `StorageService.cs` | Inventaire des disques, CHKDSK, pilotage du formatage. |
| `UsbInfoService.cs` | Requêtes au hub USB (VID/PID, vitesse négociée). |
| `BenchmarkService.cs` | Mesures d'E/S séquentielles et aléatoires sans cache. |
| `Models.cs` | Modèles de données. |
| `Scripts\Inventory.ps1`, `Scripts\Format.ps1` | Inventaire PowerShell et formatage élevé. |
| `Assets\` | Icône de l'application et son générateur (`make_icon.py`, Python + Pillow). |
| `Tests\` | Tests C# et PowerShell. |
| `.github\workflows\build.yml` | Compilation et tests sur GitHub Actions ; conserve la version portable non signée comme artefact. |

### Limites

- APFS reste propre à la version Mac ; NTFS le remplace ici. FAT32 ne permet pas le test de 4 Gio.
- Seuls les volumes locaux dotés d'une lettre et associés à un disque physique sont listés. Un disque sans partition ou sans lettre doit d'abord être préparé dans Gestion des disques.
- Les informations USB ne sont jamais déduites du nom commercial. Certains pilotes refusent les requêtes de hub : l'application affiche alors « Non disponible ». SuperSpeedPlus est affiché « 10 Gbit/s ou plus », sans inventer de distinction 10 / 20 Gbit/s.
- Un débit faible peut provenir du support lui-même et ne prouve pas un défaut de câble. Les tests mesurent les performances, pas la capacité réelle complète ni la santé SMART.
- CHKDSK a besoin des droits administrateur : le diagnostic les demande (fenêtre UAC) pour la seule étape CHKDSK. Si vous refusez, le diagnostic continue sans CHKDSK et l'indique. Ne lancez pas TechnUSB entier en administrateur : ce n'est jamais nécessaire, et un avertissement s'affiche dans la barre d'état si vous le faites. TechnUSB n'ajoute aucune option de réparation CHKDSK et ne programme aucune réparation au redémarrage. Une vérification CHKDSK refusée ne devient jamais un résultat « sain ».
- Les fichiers temporaires de test sont ouverts en exclusif et supprimés par Windows à la fermeture de leur handle, y compris après annulation.

### État de la validation

Vérifié sur la machine de développement : compilation, détection du disque interne et interface, E/S sans cache, annulation et nettoyage. Vérifié à la main sur une vraie clé USB : formatage en FAT32, exFAT et NTFS, diagnostic CHKDSK (confirmation Windows acceptée puis refusée) et bouton **Ouvrir dans l’Explorateur**. Reste à vérifier à la main : le message « Demande expirée » quand la confirmation Windows arrive après plus de 2 minutes. L'exécutable n'est pas signé numériquement.

### Sécurité

Pour signaler une faille en privé, voir la [politique de sécurité](SECURITY.md). Merci de ne pas ouvrir de ticket public.

### Licence

TechnUSB est distribué sous [licence MIT](LICENSE).

### Références techniques

- [IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/usbioctl/ni-usbioctl-ioctl_usb_get_node_connection_information_ex) (requêtes de vitesse USB)
- [USB_NODE_CONNECTION_INFORMATION_EX_V2](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/usbioctl/ns-usbioctl-_usb_node_connection_information_ex_v2) (indicateurs SuperSpeed)

Les structures natives sont conformes aux en-têtes du SDK Windows installé.
