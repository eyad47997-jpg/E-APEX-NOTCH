# Build E APEX NOTCH for Windows 11

Editable source: E.DynamicIsland folder. Project file: E.DynamicIsland/E.DynamicIsland.csproj. Phone browser files: mobile folder. The portable and GitHub ZIP folders are compiled outputs.

Requirements: Windows 11 x64, official .NET 8 SDK, and internet access for the first NuGet restore. This workspace includes a local .NET 8 SDK under work/sdk; the script uses it automatically. A standalone source ZIP does not include the SDK.

From this folder in PowerShell, run:

    .\Build-Windows11.ps1

Or run these commands yourself:

    dotnet restore .\E.DynamicIsland\E.DynamicIsland.csproj --runtime win-x64
    dotnet publish .\E.DynamicIsland\E.DynamicIsland.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none --output .\portable-0.8

Output: portable-0.8/E.ApexNotch.exe. Keep the mobile directory and other published files beside it. This project targets Windows 10 build 19041 or later, including Windows 11; this is a build target, not a live compatibility test.

Building and signing are separate steps. A trusted Authenticode signature requires a valid code-signing certificate issued by a CA in Microsoft's Trusted Root Program, with its private key available to the publisher. No such certificate is available in this workspace or the checked Windows certificate stores, so this build remains unsigned. Do not create a self-signed certificate for public distribution or install a new root certificate just to suppress Smart App Control.

When a trusted certificate is obtained, install the Windows SDK SignTool and use Microsoft's official signing instructions. Sign the EXE and any unsigned binaries you own; the Microsoft runtime DLLs in this output already carry valid signatures and should not be modified. For a certificate with a private key in CurrentUser/My, replace THUMBPRINT and TIMESTAMP_URL below with the values supplied by the certificate issuer:

    signtool sign /fd SHA256 /sha1 THUMBPRINT /s My /tr TIMESTAMP_URL /td SHA256 .\portable-0.8\E.ApexNotch.exe
    signtool verify /pa /v .\portable-0.8\E.ApexNotch.exe

Microsoft Store MSIX distribution is another official route; the Store signs the accepted package, but the publisher account must be verified.

Rebuilding changes the file hash and does not by itself clear Smart App Control. The current Windows device blocks the unsigned build, so the updated interface could not be visually tested there.
