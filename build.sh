#!/bin/sh
# Builds dist/Ounce2NX-Easy.exe, a Windows app for the .NET Framework 4.8 that
# ships with Windows 10 and 11, using Mono's C# compiler (Linux or macOS).
#
#   Ubuntu:  sudo apt-get install mono-devel && ./build.sh
#
# It compiles against the .NET Framework 4.8 reference assemblies, not Mono's
# own libraries: those have newer methods that Windows' .NET Framework lacks,
# and an exe that calls one crashes on Windows ("Method not found").
set -e
cd "$(dirname "$0")"
API=/usr/lib/mono/4.8-api
[ -f "$API/mscorlib.dll" ] || { echo "Missing $API: install mono-devel" >&2; exit 1; }
mkdir -p dist
mcs -langversion:7 -target:winexe -platform:anycpu -optimize+ -nowarn:414 \
    -nostdlib -noconfig -lib:"$API" -lib:"$API/Facades" \
    -r:mscorlib.dll -r:System.dll -r:System.Core.dll -r:System.Windows.Forms.dll \
    -r:System.Drawing.dll -r:System.Web.Extensions.dll \
    -win32icon:src/app.ico -resource:src/o2n-easy.sh,o2n-easy.sh \
    -out:dist/Ounce2NX-Easy.exe src/Ounce2NXEasy.cs
echo "Built dist/Ounce2NX-Easy.exe"
