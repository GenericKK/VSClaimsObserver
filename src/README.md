# Claims Observer 1.5.1

Client-side mod for Vintage Story 1.22.0 – 1.23.0-pre.3. Enable the NPC Land Claims layer and hover over a highlighted area to see its owner. The tooltip respects the ShowClaimDescription and ShowCoordinates settings.

## Commands

- `.findclaims <name>` lists the claims owned by a player.
- `.claimaccess [name]` lists other players' claims where the player is in the access list. Without a name it shows your own access, including access through your groups. The client does not know other players' group membership, so for them only direct entries are shown. `.claimaccess nogroups` shows your own access without the claims open to you only through a group.
- `.accessmode` switches claim colors between random and access-based.

`.findclaims` and `.claimaccess` show the first 28 claims in chat and write the full list to `Logs/client-main.log`.

## Build

Install the .NET 10 SDK. From your Vintage Story installation, collect the following assemblies in a local directory outside the repository.

- VintagestoryAPI.dll
- VintagestoryLib.dll
- VSEssentials.dll
- protobuf-net.dll
- cairo-sharp.dll

Run this command from the repository root, replacing the example path with that directory.

```sh
dotnet build src/ClaimsObserver.csproj -c Release -p:VintageStoryLibDir="/path/to/assemblies"
```

The default reference directory is `Lib/` at the repository root. Keep game assemblies out of version control.

## Install

Zip the contents of `src/bin/Release/` so that `modinfo.json`, `modicon.png`, `ClaimsMapFix.dll` and `assets/` are at the archive root. Replace any previous Claims Observer archive in your Vintage Story `Mods` directory and restart the game.
