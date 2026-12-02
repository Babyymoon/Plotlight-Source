# Plotlight

**Find your next home in Eorzea.** Plotlight is a Dalamud plugin by **Neeka Himari** for browsing available FFXIV housing plots, tracking your lottery entries, and traveling directly to a plot with Lifestream.

## Install with Dalamud

Copy this repository URL:

```text
https://raw.githubusercontent.com/Babyymoon/Plotlight/main/repo.json
```

1. In FFXIV, type `/xlsettings` to open Dalamud Settings.
2. Go to **Experimental** → **Custom Plugin Repositories**.
3. Paste the URL, click **+**, then click **Save and Close**.
4. Type `/xlplugins`, search for **Plotlight**, and install it.
5. Type `/plotlight` to open the plugin.

## Available Plots

Plotlight starts on your character’s **Home Server**. Switch worlds to browse elsewhere, or filter by housing district, plot size, and eligibility for personal or Free Company housing.

The list shows each plot’s **lottery status**, ward and plot number, price, reported participant count, and when the plot was last reported. Sort by entry count to see where competition is lowest. **Last refresh** shows when Plotlight last successfully fetched data for the selected world, whether the refresh was automatic or manual.

## My Entries

After entering the lottery in-game, select the plot and click **Mark as entered**. The plot stays marked in the main list and also appears under **My Entries** for that character.

- Save your **personal lottery number** and view it alongside the plot’s **Total Entries**.
- Refresh the reported participant count for each saved plot.
- See how long until the results open and how much time remains to claim the plot during the results period.
- Set reminders for **two days before**, **one day before**, or **when the results period begins**.

## Direct navigation with Lifestream

With **Lifestream** installed and enabled, select a plot and click **Go to** from **Available Plots** or **My Entries**. Plotlight passes the exact world, district, ward, and plot to Lifestream, which handles teleporting and walking to the destination. [Lifestream on GitHub](https://github.com/NightmareXIV/Lifestream)

## Themes and HUD shortcut

Choose **Dark**, **Light**, **Retrowave**, or **Purple** in Settings. Minimize Plotlight to a movable house icon on your HUD. A small gold dot appears when one of your saved plots is in its results period.

## Data and credits

Housing data comes from community reports via **PaissaDB**. Availability and participant counts can change between reports, and unknown counts are shown as **Unknown**. Your saved entries and personal lottery numbers are stored locally in your Dalamud configuration. [PaissaDB on GitHub](https://github.com/zhudotexe/FFXIV_PaissaDB)

<details>
<summary>Developer notes (German)</summary>

## Lokaler Spieltest

1. Das Testpaket in einen festen Ordner entpacken. DLL und JSON bleiben zusammen.
2. In FFXIV mit XIVLauncher `/xlsettings` öffnen. Unter **Experimental** bei den Entwickler-Plugin-Speicherorten den vollständigen Pfad zur entpackten `HousingBoard.dll` eintragen. Einstellungen speichern.
3. Unter `/xlplugins` im Bereich **Dev Tools** das Plugin neu einlesen und aktivieren, falls es nicht bereits geladen ist.
4. Mit `/plotlight` öffnen. Das Haus-Symbol lässt sich anklicken und ziehen.

Die Heimatwelt des eingeloggten Charakters ist die Vorauswahl. Ein Wechsel der Welt im Dropdown ändert nur die Suche. Wähle eine Zeile und klicke nach deiner Bewerbung im Spiel auf **Mark as entered**. Markierungen und Erinnerungen liegen in der lokalen Dalamud-Konfiguration.

Die Plot-Liste ruft die öffentlichen Lese-Endpunkte von [PaissaDB](https://github.com/zhudotexe/FFXIV_PaissaDB) ab. Die Daten stammen aus Community-Meldungen. Die Spalte **Last Reported** zeigt den Zeitstempel der letzten Meldung. Persönliche Losdaten werden nicht an PaissaDB gesendet. Erinnerungen benötigen einen gemeldeten Lotterietermin. Die Ergebnisfrist wird mit der regulären Dauer von vier Tagen berechnet.

## Lokaler Build und GitHub-Release

Voraussetzungen sind ein .NET-10-SDK und Dalamud-API-15-Assemblies. Bei einer anderen Installationsstruktur den DLL-Ordner mit `-DalamudLibPath` angeben.

```powershell
./build.ps1
./New-RepositoryEntry.ps1 -GitHubRepository OWNER/REPO -Tag v0.1.17
```

Der Build erzeugt `build/latest.zip`. Lade dieses Paket beim passenden GitHub-Release als Asset hoch und lege die erzeugte `build/repo.json` im veröffentlichten Repository ab. Trage ihre öffentlich erreichbare Raw-URL in Dalamuds **Custom Plugin Repositories** ein. Aktualisiere vor einem neuen Release die Assembly-Version im Code und im Plugin-Manifest.

## Erste Veröffentlichung

Das lokale Repo verwendet den Branch `main`. Für Dalamud muss der Plugin-Index öffentlich per HTTPS erreichbar sein. Veröffentliche den Quellcode mit `images/icon.png`, lege das zur Assembly-Version passende Git-Tag an und verwende denselben Tag für das GitHub-Release. Das Release-Asset heißt `latest.zip`. Veröffentliche danach die generierte `repo.json` im Root von `main`.

Für die erste Version kann das vorgebaute Paket verwendet werden. Benenne dazu `Plotlight-0.1.17.zip` in `latest.zip` um und lege es zusammen mit `HousingBoard.json` in den lokalen Build-Ordner, bevor du `New-RepositoryEntry.ps1` ausführst. Verwende unter **Custom Plugin Repositories** den Raw-Link zu `repo.json`.

</details>
