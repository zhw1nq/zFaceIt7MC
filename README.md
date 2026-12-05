<div align="center">
  <h2><strong>zFaceIt7MC</strong></h2>
  <h3>High-Performance FaceIT Scoreboard for CS2 (SwiftlyS2)</h3>
</div>

<p align="center">
  <img src="https://img.shields.io/badge/SwiftlyS2-CS2-orange" alt="SwiftlyS2">
  <img src="https://img.shields.io/badge/.NET-10.0-blue" alt=".NET 10.0">
  <img src="https://img.shields.io/badge/Author-vhming-green" alt="Author">
</p>

Display FaceIT Level, Challenger, Ban, or Unranked pins directly on the CS2 scoreboard (TAB) with zero lag and maximum efficiency, plus an interactive in-game FaceIT Lookup menu (`!faceit-lookup` / `!fil`).

---

## 🌟 Features

- **Multi-Provider API Architecture**:
  - **Default**: Official FaceIT Data API v4 (`https://open.faceit.com/data/v4`) using `FaceitApiKey` (`Authorization: Bearer`).
  - **Custom `7mc-api` (Optional Priority)**: When `7mc-api.Enabled` is `true`, always queries `{Url}/server/faceit/player/{steamid}` (default `https://server.vhming.com`, header `API-SERVER-KEY`) first, and automatically falls back to Official FaceIT API v4 if `7mc-api` fails or is unreachable.
- **In-Game FaceIT Lookup Menu (`!faceit-lookup` / `!fil`)**:
  - Lists all online players on the server with their FaceIT level & ELO summary.
  - Clicking a player opens a detail submenu showing SteamID64, FaceIT Nickname, Status, ELO, Matches, Win Rate, K/D, ADR, Recent Results, and a Refresh Data button.
- **Custom Collectible Coins & Pins**:
  - **Level 1 – 10**: Item IDs `1061, 1032, 1041, 1074, 1067, 1088, 1039, 1055, 1087, 1017`.
  - **Challenger**: Item ID `1089` (when player is Challenger).
  - **Banned**: Item ID `1018` (when player is Banned on FaceIT - highest priority).
  - **Null / Unranked**: Item ID `5138` (when player has no FaceIT account).
- **Temporary In-Match Custom Token Overrides**:
  - Assign custom tokens or badges via `!custom-token` for testing or events.
  - **Match-Only**: Stored in RAM only, never written to disk, auto-cleared on map change/unload or player disconnect.
- **Event-Driven & Extreme Optimization**:
  - **Zero Tick Spam**: Updates are triggered on `player_spawn`, `round_freeze_end`, and on-connect completion.
  - **Smart Dirty-Checking**: If slot 5 already matches the target coin, the plugin exits immediately.
- **Thread-Safety & Crash-Resistant**:
  - All schema / rank manipulations are executed on the Main Thread via `Core.Scheduler.NextTick`.
  - Local cache uses **Atomic File Replacement** (`.tmp` + atomic rename).

---

## ⚙️ Configuration (`configs/plugins/zFaceIt7MC/config.jsonc`)

The configuration file is automatically generated from `config.template.jsonc` on first load:

```jsonc
{
  "FaceIT": {
    // Default Official FaceIT API Key (from https://developers.faceit.com/)
    "FaceitApiKey": "",
    "FaceitApiBaseUrl": "https://open.faceit.com/data/v4",

    // Custom 7MC API (when Enabled: true, always tried first; falls back to Official FaceIT API on error)
    "7mc-api": {
      "Enabled": false,
      "Url": "https://server.vhming.com",
      "ApiKey": "",
      "ApiKeyHeader": "API-SERVER-KEY"
    },

    "RequestTimeoutSeconds": 8,
    "MaxConcurrentRequests": 4,

    "LevelCoins": {
      "1": 1061, "2": 1032, "3": 1041, "4": 1074, "5": 1067,
      "6": 1088, "7": 1039, "8": 1055, "9": 1087, "10": 1017
    },
    "ChallengerCoinId": 1089,
    "BannedCoinId": 1018,
    "NullCoinId": 5138,

    "CustomTokens": {
      "lycaon": { "Id": 1016, "Name": "Lycaon PIN" },
      "ellen": { "Id": 1069, "Name": "Ellen PIN" },
      "thuys": { "Id": 1083, "Name": "Thuys PIN" },
      "tnim": { "Id": 1070, "Name": "tniM PIN" }
    },

    "EnableToggleCommand": false,
    "EnableLookupCommand": true,
    "LookupPermission": "",
    "LookupMenuMaxVisibleItems": 5,
    "LookupMenuPlaySound": true,
    "LookupRefreshCooldownSeconds": 900,
    "LookupColors": {
      "Level1": "#CCCCCC",
      "Level2": "#1CE400",
      "Level3": "#1CE400",
      "Level4": "#FFC800",
      "Level5": "#FFC800",
      "Level6": "#FFC800",
      "Level7": "#FFC800",
      "Level8": "#FF6309",
      "Level9": "#FF6309",
      "Level10": "#FE1F00",
      "Challenger": "#FFD700",
      "Banned": "#FE1F00",
      "Unranked": "#808080"
    },

    "CustomTokenPermission": "admin.faceit.customtoken",
    "CustomTokenOverrides": {
      "76561199801916052": "tnim",
      "76561199048943334": "ellen",
      "76561198258827919": "lycaon",
      "76561199142396693": "thuys"
    },

    "CacheExpiryHours": 24,
    "RetryDelayMinutes": 5,
    "AutoSaveIntervalSeconds": 120,
    "SafetyCheckIntervalSeconds": 3.0
  }
}
```

---

## 🎮 Commands

### 1. Player Commands
| Command | Aliases | Description | Permission |
| :--- | :--- | :--- | :--- |
| `!faceit` | `!fi` | Toggles player's own FaceIT badge display (on/off) | Everyone (Disabled if `EnableToggleCommand: false`) |
| `!faceit-lookup` | `!fil` | Opens interactive menu of online players & their FaceIT stats (`!fil [player\|steamid]`) | `LookupPermission` (empty = everyone) |

---

### 2. Custom Token Commands (Temporary - Match Only)

> [!NOTE]
> All custom token modifications made via commands are **strictly in-memory (temporary)**. They are **never saved to the cache file** and are **automatically cleared upon map change / match end or player disconnect**.

| Command | Aliases | Syntax | Description | Permission |
| :--- | :--- | :--- | :--- | :--- |
| `!custom-token` | `!customtoken`, `!ctoken` | `!custom-token <player\|steamid> <1-10\|challenger\|ban\|null\|<custom_token>>` | Sets a temporary custom token or FaceIT rank | `admin.faceit.customtoken` |
| `!custom-token` | `!customtoken`, `!ctoken` | `!custom-token <1-10\|challenger\|ban\|null\|<custom_token>>` | Sets a temporary custom token or FaceIT rank for yourself | `admin.faceit.customtoken` |
| `!custom-token` | `!customtoken`, `!ctoken` | `!custom-token <player\|steamid> reset` (or `clear`) | Clears token override and restores real API stats | `admin.faceit.customtoken` |
| `!custom-token` | `!customtoken`, `!ctoken` | `!custom-token clear-all` | Clears all active temporary token overrides on the server | `admin.faceit.customtoken` |
| `!reset-token`| `!resettoken`, `!cleartoken`, `!untoken` | `!reset-token` | Clears temporary token for yourself | `admin.faceit.customtoken` |
| `!reset-token`| `!resettoken`, `!cleartoken`, `!untoken` | `!reset-token <player\|steamid>` | Clears temporary token for a specific target | `admin.faceit.customtoken` |
| `!reset-token`| `!resettoken`, `!cleartoken`, `!untoken` | `!reset-token all` | Clears all temporary token overrides on the server | `admin.faceit.customtoken` |

#### Command Examples:
- `!custom-token vhming 10` - Sets Level 10 for player `vhming` immediately.
- `!custom-token vhming lycaon` - Sets exclusive `Lycaon PIN` custom token badge for `vhming`.
- `!custom-token 76561199801916052 ellen` - Sets `Ellen PIN` custom badge for target SteamID.
- `!custom-token 76561199801916052 challenger` - Sets Challenger badge for target SteamID.
- `!custom-token vhming ban` - Sets Banned badge for `vhming`.
- `!reset-token vhming` - Restores `vhming` back to real API data.
- `!reset-token all` - Clears all temporary token overrides on the server.

*Server console can also execute these commands without any permission restrictions.*

---

## 🛠️ Building & Packaging

```bash
# Build the plugin
dotnet build

# Publish and create release zip package
dotnet publish -c Release
```

The compiled package and zip file will be generated in `build/publish/zFaceIt7MC` and `build/zFaceIt7MC.zip`.
