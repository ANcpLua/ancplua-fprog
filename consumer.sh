#!/usr/bin/env bash
# Packs the analyzers and builds a project that references the package: does the compiler load it and report?
set -euo pipefail
root=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
dotnet pack "$root/ANcpLua.Fprog.Analyzers" -c Release -o "$work/feed" -p:Version=99.0.0 -v quiet -nologo
cp "$root/global.json" "$work/"
cat > "$work/nuget.config" <<'XML'
<configuration><packageSources><clear /><add key="feed" value="feed" /></packageSources></configuration>
XML
cat > "$work/Consumer.csproj" <<'XML'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageReference Include="ANcpLua.Fprog.Analyzers" Version="99.0.0" PrivateAssets="all" /></ItemGroup>
</Project>
XML
cat > "$work/Pets.cs" <<'CS'
public sealed record Cat;
public sealed record Dog;
public union Pet(Cat, Dog);
public static class Pets
{
    public static int All(Pet pet) => pet switch { Cat => 1, _ => 2 };
    public static void Some(Pet pet) { switch (pet) { case Cat: break; } }
    public static Pet None() => default;
    public static int Right(Pet pet) => pet switch { Cat => 1, Dog => 2 };
}
CS
built=$(cd "$work" && NUGET_PACKAGES="$work/packages" dotnet build Consumer.csproj -nologo) || { echo "$built"; exit 1; }
found=$(sed -nE 's/.*Pets\.cs\(([0-9]+),[0-9]+\): warning ([A-Z]+[0-9]+).*/\1 \2/p' <<< "$built" | sort -u)
if [[ "$found" != $'6 FP0501\n7 FP0502\n8 FP0404' ]]; then
    echo "$built"
    exit 1
fi
echo "consumer: the package reports what it should"
