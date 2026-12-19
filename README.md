# Hawks's SR-3M Metal Gear Solid Δ

Eleven attachments bring the Metal Gear Solid Δ crossover from Delta Force to the SR-3M in SPT 4.1.6. Build it with the Shadow wire stock, Scorpio rear grip, RK-0 foregrip, tactical handguard, receiver cover, cloth-wrapped SMG Echo suppressor and VSS dovetail optics mount. Choose a wrapped or bare stock and a 22-round or 45-round magazine. The 45-round magazine with a pull tab gives one more point of ergonomics than the plain version.

The 22-round magazine fits slots that accept the standard 20-round VSS magazine. Both 45-round variants follow the standard 30-round magazine, including compatible slots on modded weapons registered before this mod runs.

## Installation

Extract the release ZIP into your SPT game directory. The package includes the server mod and its eleven item bundles. Item names and descriptions are available in English, Chinese and Japanese.

## Building

Set `SPT_RUNTIME` to your local SPT_Runtime directory and build `Server/Hawks.Sr3mSnake.csproj` with the .NET 10 SDK. The asset build script takes its mesh and texture inputs from `SR3M_ASSETS` and reads the native donor assets from the local game. The compatibility check uses the local WTT Content Backport and EAE handguard fixtures.

Third-party models, textures and trademarks belong to their respective owners.
