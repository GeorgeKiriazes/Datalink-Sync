# Web version

The same app as a web page: **https://georgekiriazes.github.io/Datalink-Sync/**

It needs Chrome, Edge, or Firefox 151 or newer on a computer to reach the Pico. Other browsers can only
send with a CRT monitor, where the timing is less exact than in the Windows app, or run the simulated sync.
What you type is saved in the browser. **File, Save Backup** makes a `data.json` that the Windows app can also read (put it in
`%APPDATA%\TimexDataLink`), and **File, Open Backup** reads one.

## What is in this folder
Only what is different from the Windows app. The rest is used from the main folders, so a change there reaches both.

| Here | |
|---|---|
| `Bridge.cs` | Lets the page use the C# code |
| `Help` | Help pages that differ from the Windows app's |
| `wwwroot` | The page: `js/adapter.js` talks to the Pico, `js/screen.js` sends with a CRT monitor, `js/ui.js` draws the windows, the other scripts are the windows themselves |

| Used from the main folders | |
|---|---|
| `src/Datalink.Core` | The watch protocol and tunes |
| `src/Datalink.App` | `Store.cs`, `Typed.cs`, `CsvImport.cs` and the help pages |
| `assets` | Artwork, sounds, WristApps and time zones |

## Try it on your own computer
With the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Python](https://www.python.org), from the main folder:

```powershell
dotnet publish web -c Release -o artifacts/web
python -m http.server 8000 --bind 127.0.0.1 -d artifacts/web/wwwroot
```

Then open http://127.0.0.1:8000. A push to `main` publishes the page by itself, through
[this workflow](../.github/workflows/web.yml).
