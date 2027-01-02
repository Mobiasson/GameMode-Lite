# GameMode Lite

A small Windows tray app that closes the background apps you choose when a game starts, and opens them again when you are done.

> **This project is vibe coded.** The code was written with AI (Claude) from my ideas and testing. Expect rough edges, and use it at your own risk.

## Why

To free up memory and processor time for the game, without having to close and reopen the same apps by hand every time.

## What it does

- Notices games by program name, or through Steam
- Closes only the apps on your own list
- Opens them again about 2 minutes after the game ends
- Can close the Riot Client about 30 seconds after you close TFT (off by default). It waits if another Riot game is open, and leaves Vanguard alone
- Can also close [TFT Item Helper](https://github.com/Mobiasson/TFT-helper) and its terminal about 10 seconds after you close TFT (off by default)
- Never closes Windows, security, anti-cheat, Steam or driver programs
- Leaves the games themselves alone

**Check the list before you save it.** The first start suggests a couple of apps, and nothing is closed until you press Save. An app marked **Force** is ended if it doesn't close by itself, and unsaved work in it is lost.

## Build and run

There is no ready-made download. Building needs nothing extra, because it uses the compiler that comes with Windows:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Then start `GameModeLite.exe`. Right-click the gamepad icon by the clock for settings.

Tests: `tests\run.ps1`
