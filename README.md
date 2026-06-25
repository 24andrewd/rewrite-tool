# Rewrite — local Copilot-style rewrite popup (Windows)

Select text **anywhere** in Windows → tap your MX Master 3 button → a popup appears at the cursor with rewrite options → pick one → **Apply** pastes it straight back over your selection. It streams the result live (like Copilot) from your own **LM Studio** server, so nothing leaves your network.

Native **C# / WinForms** app. GitHub compiles it into a single **`Rewrite.exe`** that needs **no AutoHotkey and no .NET install** to run.

## Get the exe
The included GitHub Action builds it for you. After pushing this repo, open the **Actions** tab → latest **build** run → download **`Rewrite-exe`** from **Artifacts**. For a permanent link, push a tag (`git tag v1.0.0 && git push origin v1.0.0`) and grab it from **Releases**.

## Run it on Windows 11
1. **LM Studio**: Developer tab → load a model → **Start Server** (port 1234). If LM Studio is on another PC, enable **Serve on Local Network** and allow port 1234 through its firewall.
2. Run **`Rewrite.exe`** (unsigned → SmartScreen: *More info → Run anyway*). A tray icon appears, listening on **Ctrl+Alt+R**.
3. Right-click tray → **Settings** → set **Server URL** (e.g. `http://192.168.1.50:1234`) → **Detect** → **Save**.
4. In **Logi Options+**, map an MX Master 3 button → **Keystroke** → **Ctrl+Alt+R** (All Applications).

## Using it
Select text → press the button → popup loads it. Add optional **context**, then click **Improve / Casual / Concise / Professional**, type a **custom instruction**, or **Compare all 4**. **Stop** cancels a running generation. **Apply** pastes back over your selection; **Copy** to clipboard. Settings live in `%AppData%\RewriteTool\config.json`.
