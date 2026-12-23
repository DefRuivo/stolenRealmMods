#!/usr/bin/env bash
# SR1411-10 — replay offline do parecer (EventGoldRewardsX10 x 1.4.11 / public 27153428).
# Uso: bash tests/EventGoldRewardsX10.PinCheck/replay.sh
# Nao abre o jogo, nao instala, nao faz deploy: apenas build Release com -p:DeployToBepInEx=false,
# checagem de guarda/vinculos por Mono.Cecil e a suite offline de GoldPolicy.
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd -W)"
WORK="$ROOT/scratch/sr1411-10-review/replay"
REF="C:/Users/Pichau/AppData/Local/hermes/state/sr1411-review/referencias/27153428/lib"
OLD_LIB="C:/dev/stolen-realm/lib/Assembly-CSharp.dll"
BASE_REF="${BASE_REF:-6d9fdbca921e147b122e00d5e410bbe61658a072}"
PKG="$ROOT/scratch/sr1411-10-review/pkg/plugins/EventGoldRewardsX10/EventGoldRewardsX10.dll"
export PATH="$HOME/.dotnet/tools:$PATH"
rm -rf "$WORK"; mkdir -p "$WORK/src-base" "$WORK/out-base" "$WORK/out-cand" "$WORK/pincheck" "$WORK/offline"

echo "== 1. fonte publica $BASE_REF -> src-base"
git -C "$ROOT" archive "$BASE_REF" EventGoldRewardsX10 | tar -x -C "$WORK/src-base"
echo "src-base sha256: $(find "$WORK/src-base/EventGoldRewardsX10" -type f | sort | xargs sha256sum | sha256sum | cut -d' ' -f1)"

echo "== 2. build base (sem correcao)"
dotnet build "$WORK/src-base/EventGoldRewardsX10/EventGoldRewardsX10.csproj" -c Release \
  -p:CommonLibDir="$REF" -p:DeployToBepInEx=false -o "$WORK/out-base" > "$WORK/build-base.log" 2>&1
echo "build-base exit=$? $(sha256sum "$WORK/out-base/EventGoldRewardsX10.dll" 2>/dev/null)"
echo "deploy-lines=$(grep -c 'Deploy' "$WORK/build-base.log" || true)"

echo "== 3. build candidato (worktree)"
rm -rf "$ROOT/EventGoldRewardsX10/bin" "$ROOT/EventGoldRewardsX10/obj"
dotnet build "$ROOT/EventGoldRewardsX10/EventGoldRewardsX10.csproj" -c Release \
  -p:CommonLibDir="$REF" -p:DeployToBepInEx=false -o "$WORK/out-cand" > "$WORK/build-cand.log" 2>&1
echo "build-cand exit=$? $(sha256sum "$WORK/out-cand/EventGoldRewardsX10.dll" 2>/dev/null)"
echo "deploy-lines=$(grep -c 'Deploy' "$WORK/build-cand.log" || true)"

echo "== 4. PinCheck"
dotnet build "$ROOT/tests/EventGoldRewardsX10.PinCheck/EventGoldRewardsX10.PinCheck.csproj" -c Release \
  -p:CommonLibDir="$REF" -o "$WORK/pincheck" > "$WORK/pincheck-build.log" 2>&1
echo "pincheck-build exit=$?"
PIN="$WORK/pincheck/EventGoldRewardsX10.PinCheck.dll"

run() { # $1=label $2=mod dll $3=target dll
  echo "-- $1"
  dotnet "$PIN" "$2" "$3" | tee "$WORK/pin-$1.log" | tail -n 20
  echo "exit=${PIPESTATUS[0]}"
}

run "base-x-1.4.11"     "$WORK/out-base/EventGoldRewardsX10.dll" "$REF/Assembly-CSharp.dll"
run "cand-x-1.4.11"     "$WORK/out-cand/EventGoldRewardsX10.dll" "$REF/Assembly-CSharp.dll"
run "base-x-1.4.9"      "$WORK/out-base/EventGoldRewardsX10.dll" "$OLD_LIB"
run "cand-x-1.4.9"      "$WORK/out-cand/EventGoldRewardsX10.dll" "$OLD_LIB"
if [ -f "$PKG" ]; then
  run "publicada-x-1.4.11" "$PKG" "$REF/Assembly-CSharp.dll"
  run "publicada-x-1.4.9"  "$PKG" "$OLD_LIB"
else
  echo "-- publicada-x-*: pacote ausente em scratch/sr1411-10-review/pkg (baixe o ZIP 0.1.0 e extraia); Nao executado"
fi

echo "== 5. suite offline de GoldPolicy"
dotnet build "$ROOT/tests/EventGoldRewardsX10.Offline/EventGoldRewardsX10.Offline.csproj" -c Release -o "$WORK/offline" > "$WORK/offline-build.log" 2>&1
echo "offline-build exit=$?"
dotnet "$WORK/offline/EventGoldRewardsX10.Offline.dll" | tee "$WORK/offline.log" | tail -n 3
echo "offline exit=${PIPESTATUS[0]}"

echo "== 6. IL publicado x rebuild (esperado identico) e base x candidato (esperado 1 instrucao)"
if [ -f "$PKG" ]; then
  ilspycmd -il "$PKG" > "$WORK/il-pkg.il" 2>/dev/null
  ilspycmd -il "$WORK/out-base/EventGoldRewardsX10.dll" > "$WORK/il-base.il" 2>/dev/null
  echo "il pkg-vs-base diff lines: $(diff "$WORK/il-pkg.il" "$WORK/il-base.il" | wc -l)"
fi
ilspycmd -il "$WORK/out-cand/EventGoldRewardsX10.dll" > "$WORK/il-cand.il" 2>/dev/null
echo "il base-vs-cand diff:"; diff "$WORK/il-base.il" "$WORK/il-cand.il"

echo "== replay concluido: RED esperado em base/publicada x 1.4.11; GREEN no candidato x 1.4.11"
exit 0
