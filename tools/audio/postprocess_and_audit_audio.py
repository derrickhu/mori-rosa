#!/usr/bin/env python3
"""后处理 BGM 为节拍对齐无缝循环（-16 LUFS），并对全游 58 条音频执行自动化体检。"""

import argparse
import json
import math
import re
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
AUDIO_ROOT = ROOT / "Assets/Mori/ForestSlice/Resources/Audio"
RAW_BGM_DIR = Path(__file__).resolve().parent / "raw_bgm"
OUT_BGM_DIR = AUDIO_ROOT / "Bgm"

# 按每首曲目精确 BPM 与 4/4 小节对齐，提取中段最稳的乐句并用 1 小节交叉淡化做无缝循环
BGM_SPECS = {
    "bgm_camp_day":        {"bpm": 100.0, "bars": 20, "xfade_bars": 1.0, "start_skip_sec": 7.2},
    "bgm_camp_fishing":    {"bpm": 78.0,  "bars": 8,  "xfade_bars": 0.5, "start_skip_sec": 3.077},
    "bgm_tactical_battle": {"bpm": 124.0, "bars": 12, "xfade_bars": 1.0, "start_skip_sec": 3.871},
    "bgm_boss_crisis":     {"bpm": 136.0, "bars": 12, "xfade_bars": 1.0, "start_skip_sec": 3.529},
    "bgm_city_scavenge":   {"bpm": 132.0, "bars": 24, "xfade_bars": 1.0, "start_skip_sec": 7.273},
}


def ffprobe_info(path: Path) -> dict:
    cmd = [
        "ffprobe", "-v", "error",
        "-show_entries", "stream=channels,sample_rate:format=duration,size,bit_rate",
        "-of", "json", str(path),
    ]
    out = subprocess.check_output(cmd, text=True)
    d = json.loads(out)
    st = (d.get("streams") or [{}])[0]
    fm = d.get("format") or {}
    return {
        "duration": float(fm.get("duration", 0.0)),
        "size": int(fm.get("size", 0)),
        "bit_rate": int(fm.get("bit_rate", 0)),
        "channels": int(st.get("channels", 0)),
        "sample_rate": int(st.get("sample_rate", 0)),
    }


def detect_loudness_and_silence(path: Path) -> dict:
    # 检查峰值、均方根与首部静音长度
    cmd_vol = [
        "ffmpeg", "-hide_banner", "-i", str(path),
        "-af", "volumedetect,silencedetect=noise=-42dB:d=0.01",
        "-f", "null", "-",
    ]
    proc = subprocess.run(cmd_vol, capture_output=True, text=True)
    err = proc.stderr
    max_vol = None
    mean_vol = None
    lead_sil = 0.0

    m_max = re.search(r"max_volume:\s*([-\d.]+)\s*dB", err)
    m_mean = re.search(r"mean_volume:\s*([-\d.]+)\s*dB", err)
    if m_max:
        max_vol = float(m_max.group(1))
    if m_mean:
        mean_vol = float(m_mean.group(1))

    # 若首段 silence_start == 0，则读取对应 silence_end 作为前导静音
    sil_starts = [float(x) for x in re.findall(r"silence_start:\s*([-\d.]+)", err)]
    sil_ends = [float(x) for x in re.findall(r"silence_end:\s*([-\d.]+)", err)]
    if sil_starts and sil_starts[0] <= 0.005 and sil_ends:
        lead_sil = sil_ends[0]

    return {
        "max_db": max_vol,
        "mean_db": mean_vol,
        "crest_db": (max_vol - mean_vol) if (max_vol is not None and mean_vol is not None) else None,
        "lead_silence_ms": round(lead_sil * 1000.0, 1),
    }


def measure_lufs(path: Path) -> float | None:
    cmd = [
        "ffmpeg", "-hide_banner", "-i", str(path),
        "-af", "loudnorm=I=-16:TP=-2.5:LRA=9:print_format=json",
        "-f", "null", "-",
    ]
    proc = subprocess.run(cmd, capture_output=True, text=True)
    m = re.search(r"\{[^{}]*\"input_i\"[^{}]*\}", proc.stderr, re.S)
    if not m:
        return None
    try:
        return float(json.loads(m.group(0))["input_i"])
    except Exception:
        return None


def make_seamless_bgm(name: str, cfg: dict, force: bool) -> None:
    src = RAW_BGM_DIR / f"{name}.mp3"
    dst = OUT_BGM_DIR / f"{name}.mp3"
    if not src.is_file():
        print(f"[SKIP] 缺少原始 BGM: {src}")
        return
    if dst.is_file() and not force:
        print(f"[SKIP] 已存在无缝 BGM: {dst.name}")
        return

    info = ffprobe_info(src)
    total = info["duration"]
    bar_sec = 4.0 * 60.0 / cfg["bpm"]
    xfade = cfg["xfade_bars"] * bar_sec
    target_loop = cfg["bars"] * bar_sec

    # 如果原始曲目比目标更短，自动按整数小节下调，保留首尾余量避开起止淡入淡出
    usable = max(8.0, total - 2.0)
    while target_loop + xfade > usable and cfg["bars"] > 4:
        cfg = dict(cfg)
        cfg["bars"] -= 2
        target_loop = cfg["bars"] * bar_sec

    max_start = max(0.2, total - (target_loop + xfade) - 1.0)
    start = min(cfg["start_skip_sec"], max_start)
    # 将 start 对齐到 0.5 小节，保持乐句自然起点
    if start > bar_sec * 0.5:
        start = round(start / (bar_sec * 0.5)) * (bar_sec * 0.5)
        start = min(start, max_start)

    OUT_BGM_DIR.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as td:
        td_path = Path(td)
        loop_wav = td_path / "loop.wav"

        # 经典无缝循环折叠算法：
        # 取 [start, start + target_loop] 作为主体，把紧随其后的 [start + target_loop, start + target_loop + xfade]
        # 线性淡出并叠加到主体开头的 [0, xfade]（主体开头同步等时长淡入），确保尾帧与头帧相位与能量连续！
        filter_complex = (
            f"[0:a]atrim=start={start:.4f}:duration={target_loop:.4f},asetpts=PTS-STARTPTS,"
            f"afade=t=in:st=0:d={xfade:.4f}:curve=tri[main];"
            f"[0:a]atrim=start={start + target_loop:.4f}:duration={xfade:.4f},asetpts=PTS-STARTPTS,"
            f"afade=t=out:st=0:d={xfade:.4f}:curve=tri,apad=whole_dur={target_loop:.4f}[tail];"
            f"[main][tail]amix=inputs=2:duration=first:normalize=0[mixed]"
        )
        cmd1 = [
            "ffmpeg", "-hide_banner", "-loglevel", "error", "-y",
            "-i", str(src),
            "-filter_complex", filter_complex,
            "-map", "[mixed]",
            "-ar", "44100", "-ac", "2",
            str(loop_wav),
        ]
        subprocess.run(cmd1, check=True)

        # 第一遍测量 loudnorm
        probe_cmd = [
            "ffmpeg", "-hide_banner", "-i", str(loop_wav),
            "-af", "loudnorm=I=-16:TP=-2.5:LRA=9:print_format=json",
            "-f", "null", "-",
        ]
        p = subprocess.run(probe_cmd, capture_output=True, text=True, check=True)
        m = re.search(r"\{[^{}]*\"input_i\"[^{}]*\}", p.stderr, re.S)
        if m:
            st = json.loads(m.group(0))
            ln = (
                f"loudnorm=I=-16:TP=-2.5:LRA=9:linear=true:"
                f"measured_I={st['input_i']}:measured_TP={st['input_tp']}:"
                f"measured_LRA={st['input_lra']}:measured_thresh={st['input_thresh']}:"
                f"offset={st['target_offset']}"
            )
        else:
            ln = "loudnorm=I=-16:TP=-2.5:LRA=9"

        cmd2 = [
            "ffmpeg", "-hide_banner", "-loglevel", "error", "-y",
            "-i", str(loop_wav),
            "-af", ln,
            "-c:a", "libmp3lame", "-b:a", "128k", "-ar", "44100", "-ac", "2",
            str(dst),
        ]
        subprocess.run(cmd2, check=True)
        final_info = ffprobe_info(dst)
        lufs = measure_lufs(dst)
        print(
            f"[BGM OK] {dst.name}: src={total:.1f}s -> loop={final_info['duration']:.2f}s "
            f"(start={start:.2f}s, xfade={xfade:.2f}s) size={final_info['size']/1024:.1f}KB LUFS={lufs}"
        )


def normalize_ambience_loops() -> None:
    """确保 3 条环境底噪无缝循环无接缝爆音，统一柔和响度（-20 LUFS）避免盖过主旋律。"""
    amb_dir = AUDIO_ROOT / "Ambience"
    if not amb_dir.is_dir():
        return
    for mp3 in sorted(amb_dir.glob("*.mp3")):
        info = ffprobe_info(mp3)
        lufs = measure_lufs(mp3)
        if lufs is not None and abs(lufs - (-20.0)) > 2.0:
            with tempfile.TemporaryDirectory() as td:
                tmp = Path(td) / mp3.name
                cmd = [
                    "ffmpeg", "-hide_banner", "-loglevel", "error", "-y",
                    "-i", str(mp3),
                    "-af", "loudnorm=I=-20:TP=-3.0:LRA=7",
                    "-c:a", "libmp3lame", "-b:a", "80k", "-ar", "44100", "-ac", "1",
                    str(tmp),
                ]
                subprocess.run(cmd, check=True)
                mp3.write_bytes(tmp.read_bytes())
                new_lufs = measure_lufs(mp3)
                print(f"[AMB NORM] {mp3.name}: {lufs:.1f} -> {new_lufs:.1f} LUFS ({mp3.stat().st_size/1024:.1f}KB)")
        else:
            print(f"[AMB OK] {mp3.name}: dur={info['duration']:.2f}s LUFS={lufs} ({info['size']/1024:.1f}KB)")


def audit_all() -> int:
    files = sorted(AUDIO_ROOT.rglob("*.mp3"))
    total_bytes = 0
    warnings = []
    errors = []

    print("\n================ 音频全量体检报告 ================")
    for f in files:
        rel = f.relative_to(AUDIO_ROOT).as_posix()
        info = ffprobe_info(f)
        st = detect_loudness_and_silence(f)
        total_bytes += info["size"]

        kind = "BGM" if rel.startswith("Bgm/") else ("AMB" if rel.startswith("Ambience/") else "SFX")
        extra = ""
        if kind == "BGM":
            lufs = measure_lufs(f)
            extra = f" LUFS={lufs:.1f}" if lufs is not None else ""
            if info["duration"] < 15.0:
                errors.append(f"{rel}: BGM 时长过短 ({info['duration']:.2f}s)")
            if info["channels"] != 2:
                warnings.append(f"{rel}: BGM 非立体声 (ch={info['channels']})")
            if lufs is not None and not (-18.5 <= lufs <= -13.5):
                warnings.append(f"{rel}: BGM 响度偏离目标 ({lufs:.1f} LUFS)")
        elif kind == "AMB":
            if info["duration"] < 4.5:
                errors.append(f"{rel}: 环境音过短 ({info['duration']:.2f}s)")
        else:
            if info["duration"] < 0.08:
                errors.append(f"{rel}: 短音效过短/可能坏文件 ({info['duration']:.3f}s)")
            if st["lead_silence_ms"] > 20.0:
                warnings.append(f"{rel}: 首部静音偏长 ({st['lead_silence_ms']}ms)")
            if st["max_db"] is not None and st["max_db"] < -12.0:
                errors.append(f"{rel}: 声音过小几乎无声 (peak={st['max_db']}dB)")

        crest_s = f"{st['crest_db']:.1f}dB" if st["crest_db"] is not None else "?"
        print(
            f"  [{kind}] {rel:<38} {info['duration']:6.2f}s  "
            f"{info['size']/1024:6.1f}KB  ch={info['channels']}  "
            f"peak={st['max_db']}dB  crest={crest_s}  leadSil={st['lead_silence_ms']}ms{extra}"
        )

    print("--------------------------------------------------")
    print(f"音频总数: {len(files)} 条 | 原始 MP3 总大小: {total_bytes / (1024*1024):.2f} MB")
    if warnings:
        print(f"警告 ({len(warnings)}):")
        for w in warnings:
            print(f"  [WARN] {w}")
    if errors:
        print(f"错误 ({len(errors)}):")
        for e in errors:
            print(f"  [ERR]  {e}")
        return 1
    print("✔ 全部音频质检通过！")
    return 0


# 短音效最大目标时长与瞬态起峰修整（防极短音效前导虚空或过长尾音）
SFX_TRIM_CAPS = {
    "sfx_ui_click.mp3": 0.20,
    "sfx_ui_back.mp3": 0.24,
    "sfx_ui_tab.mp3": 0.20,
    "sfx_ui_error.mp3": 0.36,
    "sfx_dialog_blip.mp3": 0.18,
    "sfx_chop_hit.mp3": 0.34,
    "sfx_coin_chime.mp3": 0.42,
    "sfx_combat_hit.mp3": 0.30,
    "sfx_farm_plant.mp3": 0.48,
    "sfx_fish_cast.mp3": 0.75,
    "sfx_zombie_death.mp3": 0.44,
}


def polish_sfx_transients() -> None:
    """对短音效执行精准起峰去静音（-28dB）、合理尾长收口与统一峰值归一化（-1.2dB）。"""
    for f in sorted(AUDIO_ROOT.rglob("*.mp3")):
        rel = f.relative_to(AUDIO_ROOT).as_posix()
        if rel.startswith("Bgm/") or rel.startswith("Ambience/"):
            continue
        st = detect_loudness_and_silence(f)
        info = ffprobe_info(f)
        cap = SFX_TRIM_CAPS.get(f.name)
        need_fix = (
            (st["max_db"] is not None and st["max_db"] < -4.0)
            or st["lead_silence_ms"] > 15.0
            or (cap is not None and info["duration"] > cap + 0.04)
        )
        if not need_fix:
            continue

        with tempfile.TemporaryDirectory() as td:
            td_p = Path(td)
            stage1 = td_p / "s1.wav"
            # 先按 -28dB 精确切除首部虚空（保留攻击沿），再按目标时长柔和淡出
            af1 = ["silenceremove=start_periods=1:start_duration=0:start_threshold=-28dB"]
            subprocess.run(
                ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", str(f), "-af", ",".join(af1), "-ar", "44100", "-ac", "1", str(stage1)],
                check=True,
            )
            dur1 = ffprobe_info(stage1)["duration"]
            if dur1 < 0.06:
                # 兜底：若过脆被 -28dB 切短，退回 -40dB
                subprocess.run(
                    ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", str(f),
                     "-af", "silenceremove=start_periods=1:start_duration=0:start_threshold=-40dB",
                     "-ar", "44100", "-ac", "1", str(stage1)],
                    check=True,
                )
                dur1 = ffprobe_info(stage1)["duration"]

            st1 = detect_loudness_and_silence(stage1)
            gain_db = (-1.2 - st1["max_db"]) if (st1["max_db"] is not None and st1["max_db"] > -60.0) else 0.0
            gain_db = max(-6.0, min(28.0, gain_db))

            af2 = [f"volume={gain_db:.2f}dB", "alimiter=limit=0.89:attack=2:release=40"]
            if cap is not None and dur1 > cap:
                fade = min(0.035, cap * 0.2)
                af2.append(f"atrim=0:{cap:.3f}")
                af2.append(f"afade=t=out:st={max(0.0, cap - fade):.4f}:d={fade:.4f}")

            out_tmp = td_p / f.name
            subprocess.run(
                ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", str(stage1),
                 "-af", ",".join(af2), "-c:a", "libmp3lame", "-b:a", "96k", "-ar", "44100", "-ac", "1", str(out_tmp)],
                check=True,
            )
            f.write_bytes(out_tmp.read_bytes())
            new_info = ffprobe_info(f)
            new_st = detect_loudness_and_silence(f)
            print(f"[SFX POLISH] {rel}: dur={new_info['duration']:.2f}s peak={new_st['max_db']}dB leadSil={new_st['lead_silence_ms']}ms")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--audit-only", action="store_true")
    ap.add_argument("--force", action="store_true")
    args = ap.parse_args()

    if not args.audit_only:
        for name, cfg in BGM_SPECS.items():
            make_seamless_bgm(name, cfg, force=args.force)
        normalize_ambience_loops()
        polish_sfx_transients()

    return audit_all()


if __name__ == "__main__":
    sys.exit(main())
