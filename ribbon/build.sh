#!/usr/bin/env bash
# Builds dist/DPRibbonSetup_v<version>.exe - the single-file installer.
# Works on Linux, macOS or Windows (Git Bash) with the .NET 10 SDK. Nothing in dist/ is committed.
set -euo pipefail
cd "$(dirname "$0")"
VERSION=$(grep -oPm1 '(?<=<Version>)[^<]+' src/DP.Loader/DP.Loader.csproj)
B=dist/DesignProcess.bundle
rm -rf dist && mkdir -p "$B/Contents/lisp"

for pair in net48:net48 net8.0-windows:net8 net10.0-windows:net10; do
  tfm=${pair%%:*}; dir=${pair##*:}
  dotnet publish src/DP.Loader/DP.Loader.csproj -c Release -f "$tfm" -o "$B/Contents/$dir" -v q --nologo
  # AutoCAD supplies its own API DLLs; never ship copies of them.
  rm -f "$B/Contents/$dir"/{accoremgd,acdbmgd,acmgd,AdWindows,AcWindows,AcCui,acdbmgdbrep,AcTcMgd,AcDx,AdUIMgd,AdUiPalettes,AcMr}.dll "$B/Contents/$dir"/*.pdb
  rm -rf "$B/Contents/$dir/runtimes"   # msalruntime.dll for x64 is already beside the DLL
done
cp bundle/PackageContents.xml "$B/"
cp lisp/*.lsp "$B/Contents/lisp/"
sed -i "s/AppVersion=\"[^\"]*\"/AppVersion=\"$VERSION\"/" "$B/PackageContents.xml"

(cd dist && python3 -c "import shutil; shutil.make_archive('DesignProcess.bundle','zip','DesignProcess.bundle')")
dotnet build src/DP.Setup/DP.Setup.csproj -c Release -v q --nologo -p:Version="$VERSION"
cp src/DP.Setup/bin/Release/net48/DPRibbonSetup.exe "dist/DPRibbonSetup_v$VERSION.exe"
ls -l "dist/DPRibbonSetup_v$VERSION.exe"
