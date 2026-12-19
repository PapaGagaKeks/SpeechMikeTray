# SpeechMike Tray

Ein kleines Windows-Programm, das ein altes Philips SpeechMike wieder nutzbar macht – ohne Treiber und ohne Software des Herstellers. Es sitzt im Infobereich, legt die Tasten des Geräts auf beliebige Tastenkombinationen und schaltet das Gerät per Klick ein und aus.

*English version below.*

![Einstellungsfenster](screenshot.png)

## Was es kann

- **Tasten frei belegen:** jede Taste auf eine Tastenkombination (z. B. `Alt+F1`), auf Medientasten oder auf „Gerät ein/aus". Wahlweise „halten": Die Taste bleibt gedrückt, solange man am Gerät drückt (Push-to-talk).
- **Schiebeschalter:** REC, STOP und PLAY lösen je eine Aktion beim Erreichen und beim Verlassen aus. F.RWD zählt als Taste.
- **Ein/Aus per Klick aufs Symbol:** „Ein" macht das SpeechMike zum Windows-Standardgerät für Wiedergabe und Aufnahme. „Aus" stellt die vorherigen Standardgeräte wieder her und schaltet Mikrofon und Lautsprecher des Geräts stumm.
- **Trackball schneller machen:** Tempo 1- bis 25-fach, nur für den Trackball, ohne die normale Maus zu verändern.
- **Mausfunktion abschalten:** Trackball und Maustasten des Geräts lassen sich in Windows ganz deaktivieren (fragt nach Administratorrechten).
- **Leuchtring:** grün, solange eingeschaltet; rot in Stellung REC.

Doppelklick aufs Symbol oder das Rechtsklick-Menü öffnet die Einstellungen. Alles wird in `SpeechMike.json` neben der EXE gespeichert; die Registry bleibt unberührt.

## Voraussetzungen

- Windows 10 oder 11 (64 Bit). Das nötige .NET Framework 4.8 bringt Windows mit.
- Getestet mit einem **Philips SpeechMike LFH5262** (meldet sich als „SpeechMikeII", USB `VID_0911&PID_149A`). Andere Modelle sind ungetestet; vermutlich genügt es, in `src/Device.cs` die USB-Kennung anzupassen.

## Herunterladen oder selbst bauen

Die fertige `SpeechMike.exe` liegt unter [Releases](../../releases/latest). Sie ist nicht signiert, Windows warnt deshalb beim ersten Start.

Selbst bauen: `build.cmd` aufrufen. Es nutzt den C#-Compiler, der zu Windows gehört; weitere Werkzeuge sind nicht nötig.

## Technik in Kürze

Das Gerät hat neben dem Ton drei HID-Schnittstellen: eine Maus, eine herstellerdefinierte (Usage-Seite `0xFFA0`) für die Tasten und eine für Lautstärketasten. Die Angaben unten zählen die Bytes einschließlich der führenden Report-ID 0.

Tastenmeldung (Gerät → PC, 10 Bytes): Byte 1 = `0x80`, Bytes 8 und 9 = Bitmaske.

| Bedienelement | Byte 8 | Byte 9 |
|---|---|---|
| Rückseite klein | `0x20` | |
| Schieber REC | | `0x01` |
| Schieber STOP | | `0x02` |
| Schieber PLAY | | `0x04` |
| F.FWD | | `0x08` |
| Schieber F.RWD | | `0x10` |
| EOL | | `0x20` |
| INS/OVR | | `0x40` |
| INSTR | | `0x80` |

LED-Befehl (PC → Gerät, 10 Bytes): Byte 1 = `0x02`, Byte 7 = LED-Bits.

| Wert in Byte 7 | Wirkung |
|---|---|
| `0x03` | Ring am Mikrofon grün |
| `0x0C` | Ring rot |
| `0x04` | Ring rot, blinkt langsam |
| `0x08` | Ring rot, blinkt schnell |
| `0x30` | kleine LED bei INSTR grün |
| `0xC0` | kleine LED bei INSTR rot |

Die großen Tasten neben dem Trackball und auf der Rückseite sind gewöhnliche Maustasten.

## Lizenz

MIT – frei nutzbar, auch geschäftlich, Änderungen erlaubt. Siehe [LICENSE](LICENSE).

Dieses Projekt steht in keiner Verbindung zu Philips oder Speech Processing Solutions. „SpeechMike" ist eine Marke ihres Inhabers und wird hier nur genannt, um das unterstützte Gerät zu bezeichnen.

---

# English

A small Windows tray tool that brings an old Philips SpeechMike back to life – no vendor driver or vendor software needed. It maps the device buttons to arbitrary keyboard shortcuts and switches the device on and off with one click.

## Features

- **Freely assignable buttons:** any keyboard shortcut (e.g. `Alt+F1`), media keys, or "device on/off". Optional "hold" mode keeps the key down while the button is held (push-to-talk).
- **Slide switch:** REC, STOP and PLAY each fire one action on entering and one on leaving the position. F.RWD is treated as a button.
- **On/off by clicking the tray icon:** "on" makes the SpeechMike the Windows default playback and recording device. "Off" restores the previous default devices and mutes the device's microphone and speaker.
- **Faster trackball:** speed factor 1 to 25, applied to the trackball only; your regular mouse is not affected.
- **Disable the mouse part:** trackball and mouse buttons can be disabled in Windows altogether (asks for administrator rights).
- **LED ring:** green while on, red in REC position.

Double-click the tray icon or use its context menu to open the settings. Everything is stored in `SpeechMike.json` next to the EXE; the registry is not touched. The user interface is in German.

## Requirements

- Windows 10 or 11 (64 bit). The required .NET Framework 4.8 ships with Windows.
- Tested with a **Philips SpeechMike LFH5262** (identifies as "SpeechMikeII", USB `VID_0911&PID_149A`). Other models are untested; adjusting the USB id in `src/Device.cs` is probably all it takes.

## Download or build

A ready-made `SpeechMike.exe` is available under [Releases](../../releases/latest). It is not code-signed, so Windows shows a warning on first start.

To build it yourself, run `build.cmd`. It uses the C# compiler that is part of Windows; no other tools are required.

## Protocol notes

See the two tables above: button reports arrive on the vendor-defined HID interface (usage page `0xFFA0`) with byte 1 = `0x80` and a bit mask in bytes 8 and 9; LEDs are set by sending byte 1 = `0x02` and the LED bits in byte 7 (byte counts include the leading report id 0).

## License

MIT – free to use, also commercially, and free to modify. See [LICENSE](LICENSE).

This project is not affiliated with Philips or Speech Processing Solutions. "SpeechMike" is a trademark of its owner and is used here only to name the supported device.
