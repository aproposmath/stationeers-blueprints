#! /bin/bash
set -e

export VERSION=`./get_version.py`
~/.local/share/nvim/mason/bin/csharpier format *.cs
xmllint --format StationeersBlueprints.csproj -o StationeersBlueprints.csproj
dotnet build -c Release StationeersBlueprints.csproj

cp bin/Debug/net46/StationeersBlueprints.dll .
zip -r StationeersBlueprints-${VERSION}.zip StationeersBlueprints.dll
rm StationeersBlueprints.dll
