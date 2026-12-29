# Code gallery

A static page with previews and share codes, meant to be served by GitHub Pages. The app only opens it: it downloads nothing and needs no account.

## Proposing a crosshair

Open a pull request that:

1. adds an entry to `gallery.json` with `id` (lowercase letters, digits and dashes, unique), `name`, `tags` and `code` (the `LC2:` share code from **Copy share code**; crosshairs with imported images cannot be shared);
2. adds `images/<id>.png`, a 64 × 64 preview.

The tests check that every code decodes and that its preview matches what the app draws. To write the missing or outdated previews:

```powershell
$env:LIGHTCROSSHAIR_WRITE_GALLERY = '1'
dotnet test LightCrosshair.Tests -c Release --filter FullyQualifiedName~GalleryTests
Remove-Item Env:LIGHTCROSSHAIR_WRITE_GALLERY
```

Every proposal is reviewed by the maintainer before it is merged.
