# Plotlight

Dalamud-Plugin für FFXIV. Die Seitenleiste und die dunkle Farbpalette orientieren sich an SentinelScan.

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
