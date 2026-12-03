# Winget packaging notes

This app is not yet published as a WinGet package.

Suggested next steps when you are ready to distribute installers:

1. Publish a signed MSIX or portable ZIP release on GitHub Releases.
2. Create a WinGet manifest under `manifests/f/furkangokdev/UnityProjectLauncher/`.
3. Submit the manifest to [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs).

Until then, users can install from source with:

```bash
dotnet run --project src/UnityProjectLauncher.App
```

Or download release binaries from GitHub Releases once published.
