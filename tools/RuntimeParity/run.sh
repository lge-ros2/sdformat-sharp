#!/usr/bin/env bash
# Runtime parity check: run the same workload on the netstandard2.1 SDFormat.dll under Mono and under .NET 8
# and require byte-identical output. Unity compiles the package sources and runs them on Mono, while the tests
# only run on .NET, so this catches runtime-dependent behavior (number formatting/parsing, culture handling,
# XML parsing, string comparison) that the tests cannot see.
#
# Usage: tools/RuntimeParity/run.sh
#
# Environment (all optional):
#   MONO         mono binary to use                      (default: mono from PATH)
#                e.g. <Unity>/Editor/Data/MonoBleedingEdge/bin/mono
#   CSC          C# compiler for the Mono runner         (default: csc, else mcs)
#   FACADES      directory with netstandard.dll facade   (default: <MONO>/../lib/mono/4.5/Facades, else /usr/lib/mono/4.5/Facades)
#   SDF_DLL      prebuilt netstandard2.1 SDFormat.dll    (default: built from src/SDFormat)
#   OUT          output directory                        (default: tools/RuntimeParity/out)
#   DATA_DIR     directory with the *.sdf/*.world files  (default: examples/data)
#   SKIP_DOTNET  1: skip the .NET 8 half and only run Mono (writes mono.txt, no comparison)
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
out="${OUT:-$here/out}"
data="${DATA_DIR:-$repo/examples/data}"
mono="${MONO:-mono}"

command -v "$mono" >/dev/null || { echo "mono not found: $mono" >&2; exit 2; }
mono_path="$(command -v "$mono")"
mono_real="$(readlink -f "$mono_path")"

mkdir -p "$out"
rm -f "$out"/net8.txt* "$out"/mono.txt*

# --- netstandard2.1 SDFormat.dll: the build Unity consumes.
sdf_dll="${SDF_DLL:-}"
if [ -z "$sdf_dll" ]; then
  echo "== building SDFormat (netstandard2.1)"
  dotnet build "$repo/src/SDFormat" -c Release -f netstandard2.1 --artifacts-path "$out/artifacts" -v q -nologo
  sdf_dll="$out/artifacts/bin/SDFormat/release_netstandard2.1/SDFormat.dll"
fi
[ -f "$sdf_dll" ] || { echo "SDFormat.dll not found: $sdf_dll" >&2; exit 2; }
sdf_dll="$(readlink -f "$sdf_dll")"
echo "SDFormat.dll: $sdf_dll"

# --- Mono half.
facades="${FACADES:-}"
if [ -z "$facades" ]; then
  for d in "$(dirname "$mono_real")/../lib/mono/4.5/Facades" /usr/lib/mono/4.5/Facades; do
    [ -f "$d/netstandard.dll" ] && { facades="$(cd "$d" && pwd)"; break; }
  done
fi
[ -f "$facades/netstandard.dll" ] || { echo "netstandard.dll facade not found (set FACADES)" >&2; exit 2; }

csc="${CSC:-}"
if [ -z "$csc" ]; then
  if command -v csc >/dev/null; then csc=csc; elif command -v mcs >/dev/null; then csc=mcs; else echo "no csc/mcs found (set CSC)" >&2; exit 2; fi
fi

echo "== compiling runner for Mono ($csc)"
rm -rf "$out/monoexe"
mkdir -p "$out/monoexe"
cp "$sdf_dll" "$out/monoexe/SDFormat.dll"
"$csc" -nologo -debug- -optimize+ -target:exe -out:"$out/monoexe/Runner.exe" \
  -r:System.dll -r:System.Core.dll -r:"$facades/netstandard.dll" -r:"$out/monoexe/SDFormat.dll" \
  "$here/Runner/Program.cs"

echo "== running on Mono: $("$mono" --version | head -1)"
echo "   $mono_real"
MONO_PATH="$facades${MONO_PATH:+:$MONO_PATH}" "$mono" "$out/monoexe/Runner.exe" "$data" "$out/mono.txt"

if [ "${SKIP_DOTNET:-0}" = 1 ]; then
  echo "SKIP_DOTNET=1: wrote $out/mono.txt only"
  exit 0
fi

# --- .NET 8 half.
echo "== building runner for .NET 8"
dotnet build "$here/Runner" -c Release -p:SdfDll="$sdf_dll" -o "$out/net8" --artifacts-path "$out/artifacts" -v q -nologo
echo "== running on .NET: $(dotnet --list-runtimes | grep 'Microsoft.NETCore.App 8\.' | tail -1)"
DOTNET_ROLL_FORWARD=Major dotnet "$out/net8/Runner.dll" "$data" "$out/net8.txt"

# --- compare.
for f in net8.txt mono.txt; do
  lines=$(wc -l < "$out/$f")
  echo "$f: $lines lines, $(wc -c < "$out/$f") bytes"
  # Guard against a vacuous pass: a runner that wrote (almost) nothing is not parity.
  [ "$lines" -gt 1000 ] || { echo "$f suspiciously small" >&2; exit 2; }
  [ "$(grep -c '^######## culture=' "$out/$f")" = 3 ] || { echo "$f misses a culture section" >&2; exit 2; }
done

# Raw BCL formatting differences are informational: they only matter where the library output above differs too.
if cmp -s "$out/net8.txt.bcl" "$out/mono.txt.bcl"; then
  echo "BCL probes (informational): identical"
else
  echo "BCL probes (informational): $(diff "$out/net8.txt.bcl" "$out/mono.txt.bcl" | grep -c '^<') of $(wc -l < "$out/net8.txt.bcl") lines differ (see $out/net8.txt.bcl vs mono.txt.bcl)"
fi

if cmp -s "$out/net8.txt" "$out/mono.txt"; then
  echo "PARITY OK: net8.txt and mono.txt are byte-identical"
else
  echo "PARITY FAILED: outputs differ (net8.txt vs mono.txt in $out)"
  diff -u --label net8 --label mono "$out/net8.txt" "$out/mono.txt" | head -n "${DIFF_LINES:-80}" || true
  echo "differing lines: $(diff "$out/net8.txt" "$out/mono.txt" | grep -c '^[<>]')"
  exit 1
fi
