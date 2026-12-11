# Windows payload compression benchmark

The benchmark compares the previous deflated ZIP with stored ZIP entries using the same outer compressor. It uses the shipping Brotli setting (`CompressionLevel.Optimal`), explicit Brotli quality 6, and the shipping GZip setting (`CompressionLevel.SmallestSize`). Each variant streams the ZIP into the outer compressor.

## Reproduce the benchmark

Run from the repository root in PowerShell with the SDK pinned in `global.json`. The fixture preparation uses the source snapshot and Windows wizard binaries from the revision under test. Use a fresh fixture directory for each revision.

```powershell
dotnet build src/PolyInstall.slnx -c Release
dotnet publish src/PolyInstall.Runtime.Silent -c Release -r win-x64 -o stubs/win-x64

$fixtures = 'stubs/benchmark-fixtures'
$runtime = 'src/PolyInstall.Runtime/bin/Release/net11.0/win-x64'
New-Item -ItemType Directory -Path "$fixtures/text","$fixtures/binary","$fixtures/compressed" | Out-Null
git archive HEAD --format=zip -o "$fixtures/compressed/polyinstall-source.zip"
Expand-Archive "$fixtures/compressed/polyinstall-source.zip" "$fixtures/text"
Copy-Item "$runtime/*.dll" "$fixtures/binary"
Compress-Archive "$fixtures/binary/*.dll" "$fixtures/compressed/windows-runtime.zip" -CompressionLevel Optimal

dotnet run -c Release --file tools/benchmark-payload.cs -- `
  stubs/win-x64/PolyInstall.Runtime.Silent.exe `
  "$fixtures/text" "$fixtures/binary" "$fixtures/compressed"

dotnet run -c Release --file tools/benchmark-payload.cs -- --gzip `
  stubs/win-x64/PolyInstall.Runtime.Silent.exe `
  "$fixtures/text" "$fixtures/binary" "$fixtures/compressed"
```

Use a trusted Windows x64 silent stub and local fixture directories. The harness appends the same manifest and production footer to each unsigned installer. It runs a fresh user-scope silent install each time with Add/Remove Programs registration disabled and checks each installed file against its source SHA-256 hash. Each variant has one warm-up and three measured runs.

- **Build time** includes ZIP creation, outer compression, and writing the installer. It excludes manifest parsing, file discovery and signing.
- **Install time** runs from process launch through exit. It includes payload decompression, extraction, file copying and cleanup. Hash verification runs outside the timer.
- **Build temporary bytes** are the length of the staged compressed payload. **Install temporary bytes** are the length of the decompressed ZIP plus the extracted payload. These files coexist until installer cleanup. The numbers count logical payload bytes and exclude filesystem overhead, the final install directory, logs, and the warmed single-file runtime cache.

## Windows x64 results

Measured on Windows build 26300 with .NET SDK 11.0.101, source revision `e996c21`, and an 11,873,980-byte silent stub. Times are medians. Every run verified the installed payload bytes.

| Fixture | Files | Source bytes |
| --- | ---: | ---: |
| Text-heavy source snapshot | 201 | 1,206,163 |
| Windows wizard and runtime DLLs | 225 | 110,030,648 |
| Already-compressed source and runtime ZIPs | 2 | 49,567,286 |

### Brotli

| Fixture | ZIP / Brotli | Installer bytes | Build (ms) | Install (ms) | Build temp bytes | Install temp bytes |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Text | Deflate / current | 12,188,416 | 35.1 | 547.2 | 314,169 | 1,546,460 |
| Text | Store / current | 12,122,103 | 24.7 | 539.7 | 247,856 | 2,449,870 |
| Text | Store / quality 6 | 12,098,136 | 37.9 | 522.4 | 223,889 | 2,449,870 |
| Binary | Deflate / current | 60,432,649 | 1,998.2 | 944.3 | 48,558,402 | 159,255,710 |
| Binary | Store / current | 57,046,660 | 1,508.9 | 1,048.3 | 45,172,413 | 220,094,426 |
| Binary | Store / quality 6 | 52,376,842 | 4,766.7 | 1,052.1 | 40,502,595 | 220,094,426 |
| Compressed | Deflate / current | 60,862,559 | 1,468.9 | 415.4 | 48,988,312 | 98,977,567 |
| Compressed | Store / current | 60,700,013 | 254.1 | 420.8 | 48,825,766 | 99,134,860 |
| Compressed | Store / quality 6 | 60,682,577 | 477.6 | 410.0 | 48,808,330 | 99,134,860 |

PolyInstall adopts stored ZIP entries with the current Brotli setting. Stored entries reduced the binary installer by 5.6% and its build time by 24%, while increasing temporary install storage by 60.8 MB and median install time by 11%. Quality 6 saved 13.3% on the binary installer and took 2.4 times as long to build as the baseline. Both stored variants saved less than 1% on the text and pre-compressed installer sizes. The pre-compressed fixture saw the largest build-time gain, dropping from 1,469 ms to 254 ms with the current Brotli setting.

These measurements cover one Windows host and unsigned silent installers. The solution tests cover ZIP entry methods, payload byte preservation and Unix permission metadata across build hosts.

### GZip

| Fixture | ZIP entries | Installer bytes | Build (ms) | Install (ms) | Build temp bytes | Install temp bytes |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Text | Deflate | 12,189,448 | 41.6 | 538.3 | 315,203 | 1,546,460 |
| Text | Store | 12,130,314 | 45.8 | 539.7 | 256,069 | 2,449,870 |
| Binary | Deflate | 60,936,772 | 2,650.5 | 957.4 | 49,062,527 | 159,255,710 |
| Binary | Store | 58,954,671 | 3,843.6 | 957.1 | 47,080,426 | 220,094,426 |
| Compressed | Deflate | 61,297,756 | 1,762.0 | 422.5 | 49,423,511 | 98,977,567 |
| Compressed | Store | 61,250,985 | 820.5 | 400.0 | 49,376,740 | 99,134,860 |

PolyInstall also adopts stored ZIP entries with GZip. The binary installer was 3.25% smaller and took 45% longer to build. Temporary install storage increased by 60.8 MB for that fixture. The text and pre-compressed installers saved 59,134 and 46,771 bytes respectively.
