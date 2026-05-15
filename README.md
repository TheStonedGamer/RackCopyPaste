# RackCopyPaste

A MelonLoader mod for **Data Center** that lets you copy, paste, clear, and delete entire racks and all their contents in one keypress.

## Features

- Copy a full rack — servers, switches, patch panels, and SFP/QSFP modules all included
- Paste onto any rack (or empty mount — it auto-installs the rack first)
- Pasted devices are fresh/reset: no customer, IP, or label carried over, powered off
- Clear a rack (removes all devices, keeps the rack itself)
- Delete a rack and everything inside it
- HUD readout in the top-right corner shows clipboard contents and keybinds

## Keybinds

| Key | Action |
|-----|--------|
| **End** | Copy the rack you're looking at |
| **Insert** | Paste clipboard onto the rack/mount you're looking at |
| **Delete** | Delete the rack you're looking at (rack + all devices) |
| **Home** | Clear the rack you're looking at (devices only, rack stays) |

## Installation

1. Install [MelonLoader](https://melonwiki.xyz/) for Data Center
2. Drop `RackCopyPaste.dll` into your `Data Center/Mods/` folder
3. Launch the game

## Usage

1. Look directly at a rack and press **End** to copy it
2. Look at another rack (or an empty rack mount) and press **Insert** to paste
3. If pasting onto an empty mount, the rack is auto-installed before devices are placed
4. Press **Home** to wipe all devices from a rack without removing the rack
5. Press **Delete** to remove the rack and everything in it entirely

## Requirements

- MelonLoader (net6 / Il2CppInterop build)
- Data Center (Steam)
