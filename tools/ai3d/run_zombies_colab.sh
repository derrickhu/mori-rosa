#!/usr/bin/env bash
# 一键批量调用远端 Google Colab L4 (Hunyuan3D-2) 生成 5 类丧尸高精带贴图 3D GLB 模型
#
# 使用前只需：
#   1. 在 Google Colab (L4 GPU) 顺序运行 tools/ai3d/colab_hunyuan3d.ipynb 的 Step 1 -> Step 2 -> Step 3
#   2. 复制 Step 3 输出的 HY3D_ENDPOINT 与 HY3D_TOKEN，执行：
#        HY3D_ENDPOINT="https://xxxx.trycloudflare.com" HY3D_TOKEN="xxxx" bash tools/ai3d/run_zombies_colab.sh
#
# 若本机直连 trycloudflare.com 较慢，可附加：HTTPS_PROXY=http://127.0.0.1:7897

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLI="$REPO_ROOT/tools/ai3d/hunyuan3d_cli.py"
IN_DIR="$REPO_ROOT/tools/ai3d/inputs_zombies"
OUT_DIR="$REPO_ROOT/tools/ai3d/out/zombies"
mkdir -p "$OUT_DIR"

if [[ -z "${HY3D_ENDPOINT:-}" || -z "${HY3D_TOKEN:-}" ]]; then
  echo "❌ 请先传入环境变量 HY3D_ENDPOINT 与 HY3D_TOKEN，例如："
  echo "   HY3D_ENDPOINT=https://xxxx.trycloudflare.com HY3D_TOKEN=xxxx bash tools/ai3d/run_zombies_colab.sh"
  exit 1
fi

PY="${PYTHON_BIN:-/usr/bin/python3}"

echo "🔗 绑定并探活远端 Hunyuan3D 服务: $HY3D_ENDPOINT"
"$PY" "$CLI" --save-endpoint "$HY3D_ENDPOINT" --token "$HY3D_TOKEN"

# 格式：名称:输入图文件名:octree分辨率:推理步数:最大面数（已存在 *_raw.glb 会自动跳过，只生成新增兵种！）
ITEMS=(
  "zombie_shambler:zombie_shambler.png:256:30:22000"
  "zombie_runner:zombie_runner.png:256:30:22000"
  "zombie_riot:zombie_riot.png:256:30:24000"
  "zombie_boomer:zombie_boomer.png:256:30:24000"
  "zombie_boss:zombie_boss.png:304:32:28000"
  "zombie_spitter:zombie_spitter.png:256:30:22000"
  "zombie_charger:zombie_charger.png:256:30:24000"
  "zombie_boss_mech:zombie_boss_mech.png:304:32:28000"
)

for entry in "${ITEMS[@]}"; do
  IFS=':' read -r NAME IMG OCT STEPS FACES <<< "$entry"
  SRC="$IN_DIR/$IMG"
  DST="$OUT_DIR/${NAME}_raw.glb"

  if [[ ! -f "$SRC" ]]; then
    echo "❌ 缺少输入 A-Pose 概念图: $SRC"
    exit 1
  fi
  if [[ -f "$DST" && -s "$DST" && "${FORCE_REGEN:-0}" != "1" ]]; then
    echo "⏭️ 已存在有效模型，跳过（如需重跑请设 FORCE_REGEN=1）: $DST"
    continue
  fi

  echo ""
  echo "🚀 [Hunyuan3D] 开始生成 $NAME (octree=$OCT, steps=$STEPS, max_faces=$FACES)..."
  "$PY" "$CLI" \
    --image "$SRC" \
    --output "$DST" \
    --octree "$OCT" \
    --steps "$STEPS" \
    --max-faces "$FACES"
  echo "✅ 完成: $DST ($(du -h "$DST" | awk '{print $1}'))"
done

echo ""
echo "🎉 全部 5 类丧尸 3D GLB 已拉回本地 ($OUT_DIR)！你现在可以立即关闭 Colab GPU 释放额度。"
echo "👉 下一步本机执行 Blender 5.2 自动绑骨 + 8 向动作图集烘焙："
echo "   /Applications/Blender.app/Contents/MacOS/Blender --background --python tools/ai3d/bake_zombies_3d_atlas.py -- --all"
