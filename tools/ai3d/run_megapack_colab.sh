#!/usr/bin/env bash
# 一键批量利用当前已开启的 Colab L4 (Hunyuan3D-2) 生成 8 件高复用 3D 带贴图 GLB 大礼包：
#   - 4 件载具与车载武器组件（特斯拉电弧炮塔、侧舷圆锯臂、侧舷喷火器、T4 末日重装堡垒战车）
#   - 4 件丧尸新 Boss / 精英（Z1 胖厨屠夫尸王、Z4 生化缝合实验巨兽、烈焰消防丧尸、防化电磁精英兵）
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLI="$REPO_ROOT/tools/ai3d/hunyuan3d_cli.py"
IN_PROPS="$REPO_ROOT/tools/ai3d/inputs_megapack"
IN_ZOMBIES="$REPO_ROOT/tools/ai3d/inputs_zombies"
OUT_ROOT="$REPO_ROOT/tools/ai3d/out"
OUT_ZOMBIES="$OUT_ROOT/zombies"
mkdir -p "$OUT_ROOT" "$OUT_ZOMBIES"

PY="/usr/bin/python3"

# 格式：名称:输入路径:输出路径:octree:steps:max_faces
ITEMS=(
  "turret_tesla:$IN_PROPS/turret_tesla.png:$OUT_ROOT/turret_tesla_raw.glb:256:30:22000"
  "mod_side_saw:$IN_PROPS/mod_side_saw.png:$OUT_ROOT/mod_side_saw_raw.glb:256:30:20000"
  "mod_side_flame:$IN_PROPS/mod_side_flame.png:$OUT_ROOT/mod_side_flame_raw.glb:256:30:20000"
  "truck_t4:$IN_PROPS/truck_t4.png:$OUT_ROOT/truck_t4_raw.glb:304:32:28000"
  "zombie_boss_butcher:$IN_ZOMBIES/zombie_boss_butcher.png:$OUT_ZOMBIES/zombie_boss_butcher_raw.glb:304:32:28000"
  "zombie_boss_bio:$IN_ZOMBIES/zombie_boss_bio.png:$OUT_ZOMBIES/zombie_boss_bio_raw.glb:304:32:28000"
  "zombie_pyro:$IN_ZOMBIES/zombie_pyro.png:$OUT_ZOMBIES/zombie_pyro_raw.glb:256:30:24000"
  "zombie_hazmat_elite:$IN_ZOMBIES/zombie_hazmat_elite.png:$OUT_ZOMBIES/zombie_hazmat_elite_raw.glb:256:30:24000"
)

for entry in "${ITEMS[@]}"; do
  IFS=':' read -r NAME SRC DST OCT STEPS FACES <<< "$entry"
  if [[ ! -f "$SRC" ]]; then
    echo "❌ 缺少输入概念图: $SRC"
    exit 1
  fi
  if [[ -f "$DST" && -s "$DST" && "${FORCE_REGEN:-0}" != "1" ]]; then
    echo "⏭️ 已存在有效模型，跳过: $DST"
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
echo "🎉 全部 8 件 3D 大礼包 GLB 已拉回本地！现在可以关闭 Colab GPU 释放额度！"
