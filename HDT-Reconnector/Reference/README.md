# Local reference assemblies

This folder intentionally does not contain HDT or BobsBuddy binaries. Keep those binaries outside the source tree so that source archives remain small.

For a local build, pass `/p:HdtReferenceDir=<path-to-HDT>` to MSBuild. The same path can also be supplied via the `HDT_REFERENCE_DIR` environment variable.

Required files:

- `BobsBuddy.dll`
- `HearthDb.dll`
- `Hearthstone Deck Tracker.exe`
