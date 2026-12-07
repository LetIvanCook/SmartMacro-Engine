"""Trích dữ liệu VTN-FCT 2007 từ PDF và sinh file seed cho SmartMacro.

Nguồn: Viện Dinh dưỡng (2007). Bảng thành phần thực phẩm Việt Nam. Hà Nội: Nhà xuất bản Y học.

Quy trình (chỉ dùng thư viện chuẩn của Python và Poppler `pdftotext`):
  1. Trích PDF hai lần độc lập bằng `pdftotext -layout` và `pdftotext -raw` vào một thư mục tạm
     của hệ thống (tự xóa khi xong). Không có văn bản trang nào được ghi vào repo.
  2. Đọc một bản ghi cho mỗi trang thực phẩm từ bản `-layout`; đổi tên món từ font TCVN3 sang Unicode.
  3. Kiểm tra: so chéo từng trường với bản `-raw`; năng lượng so với 4P+4G+9L; kJ so với kcal*4,184;
     tổng nước+P+L+G+xơ+tro so với 100.
  4. Chọn các món theo mã số trong sách (SELECTION), ghi file JSON seed và in báo cáo kiểm tra.

Dùng:
  python -I tools/vtn_fct/extract_vtn_fct.py --pdf <đường dẫn PDF> [--pdftotext <đường dẫn pdftotext>]
      [--out <file JSON>] [--report <file báo cáo>]

Mã thoát khác 0 nếu bộ trích không đủ 526 món, so chéo có sai khác, hoặc món được chọn thiếu số liệu.
"""
from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
import tempfile
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
DEFAULT_OUT = REPO_ROOT / "SmartMacro.Api" / "Data" / "Seed" / "vtn_fct_2007_foods.json"
EXPECTED_FOOD_PAGES = 526

# TCVN3 (ABC, TCVN 5712:1993 VN3) -> Unicode, khóa là ký tự Latin-1 mà pdftotext xuất ra.
TCVN3 = {
    0xB8: "á", 0xB5: "à", 0xB6: "ả", 0xB7: "ã", 0xB9: "ạ",
    0xA8: "ă", 0xBE: "ắ", 0xBB: "ằ", 0xBC: "ẳ", 0xBD: "ẵ", 0xC6: "ặ",
    0xA9: "â", 0xCA: "ấ", 0xC7: "ầ", 0xC8: "ẩ", 0xC9: "ẫ", 0xCB: "ậ",
    0xAE: "đ",
    0xD0: "é", 0xCC: "è", 0xCE: "ẻ", 0xCF: "ẽ", 0xD1: "ẹ",
    0xAA: "ê", 0xD5: "ế", 0xD2: "ề", 0xD3: "ể", 0xD4: "ễ", 0xD6: "ệ",
    0xDD: "í", 0xD7: "ì", 0xD8: "ỉ", 0xDC: "ĩ", 0xDE: "ị",
    0xE3: "ó", 0xDF: "ò", 0xE1: "ỏ", 0xE2: "õ", 0xE4: "ọ",
    0xAB: "ô", 0xE8: "ố", 0xE5: "ồ", 0xE6: "ổ", 0xE7: "ỗ", 0xE9: "ộ",
    0xAC: "ơ", 0xED: "ớ", 0xEA: "ờ", 0xEB: "ở", 0xEC: "ỡ", 0xEE: "ợ",
    0xF3: "ú", 0xEF: "ù", 0xF1: "ủ", 0xF2: "ũ", 0xF4: "ụ",
    0xAD: "ư", 0xF8: "ứ", 0xF5: "ừ", 0xF6: "ử", 0xF7: "ữ", 0xF9: "ự",
    0xFD: "ý", 0xFA: "ỳ", 0xFB: "ỷ", 0xFC: "ỹ", 0xFE: "ỵ",
    0xA1: "Ă", 0xA2: "Â", 0xA7: "Đ", 0xA3: "Ê", 0xA4: "Ô", 0xA5: "Ơ", 0xA6: "Ư",
}
TCVN3_CHARS = {chr(k): v for k, v in TCVN3.items()}
# pdftotext thay hai byte TCVN3 bằng glyph khác.
TCVN3_CHARS["−"] = "ư"  # 0xAD hiện thành dấu trừ
TCVN3_CHARS["μ"] = "à"  # 0xB5 hiện thành chữ mu

NUM = r"(-|[0-9]+(?:\.[0-9]+)?)"
FIELDS = ("water_g", "kcal", "kj", "protein_g", "fat_g", "carb_g", "fiber_g", "ash_g", "waste_pct")

# Danh mục S2 -> các nhóm trong sách được phép (chữ số đầu của mã số).
CATEGORIES = {
    "Tinh bột": {1, 2},
    "Đạm chính": {3, 7, 8, 9},
    "Rau củ & trái cây": {4, 5},
    "Béo & sữa": {6, 10},
}

# 114 món theo mã số trong sách: danh sách đã duyệt ở bước 0 (docs/data/S2-01_candidate_foods.csv),
# trong đó 8 món có lipid "-" được thay ở bước 1:
#   1020 -> 1002, 2007 -> 2001, 4002 -> 4054, 4029 -> 4031, 4080 -> 4072, 4086 -> 4076, 5014 -> 5015, 5044 -> 5047.
SELECTION = {
    "Tinh bột": [1001, 1002, 1003, 1004, 1005, 1007, 1009, 1010, 1011, 1012, 1013, 1017, 1018, 1022, 1023,
                 2001, 2002, 2004, 2008, 2009, 2010, 2011, 2013, 2014, 2015],
    "Đạm chính": [3004, 3007, 3010, 3015, 3017, 3025, 3032,
                  7003, 7005, 7011, 7013, 7017, 7018, 7027, 7028, 7032, 7040, 7041, 7053, 7069, 7073,
                  8003, 8011, 8019, 8020, 8022, 8023, 8024, 8026, 8029, 8034, 8040, 8051, 8052,
                  9001, 9003, 9004, 9007],
    "Rau củ & trái cây": [4001, 4003, 4005, 4007, 4010, 4015, 4016, 4027, 4030, 4031, 4036, 4039, 4054, 4055,
                          4072, 4076, 4083, 4090, 4096, 4098, 4100, 4125,
                          5001, 5002, 5006, 5007, 5011, 5015, 5017, 5022, 5035, 5040, 5042, 5047, 5051, 5052,
                          5055],
    "Béo & sữa": [6001, 6002, 6004, 6009, 6010, 6011, 6012, 6014,
                  10001, 10004, 10006, 10007, 10008, 10009],
}

ENERGY_TOLERANCE_PCT = 5.0


def tcvn3_to_unicode(s: str) -> tuple[str, str]:
    out, unknown = [], set()
    for ch in s:
        if ch in TCVN3_CHARS:
            out.append(TCVN3_CHARS[ch])
        else:
            out.append(ch)
            if ord(ch) >= 128:
                unknown.add(ch)
    return "".join(out), "".join(sorted(unknown))


def to_number(v: str | None) -> float | None:
    return None if v in (None, "-") else float(v)


def require_poppler(pdftotext: str) -> str:
    """Chỉ chấp nhận pdftotext của Poppler: bản Xpdf (ví dụ bản kèm Git for Windows) dàn trang khác
    và làm hỏng việc đọc tiêu đề một số trang."""
    proc = subprocess.run([pdftotext, "-v"], capture_output=True, text=True, encoding="utf-8", errors="replace")
    banner = (proc.stdout + proc.stderr).strip()
    if "poppler" not in banner.lower():
        raise SystemExit(f"pdftotext tại '{pdftotext}' không phải Poppler ({banner.splitlines()[0] if banner else 'không rõ phiên bản'}). "
                         "Cài Poppler và truyền đường dẫn bằng --pdftotext.")
    return banner.splitlines()[0]


def run_pdftotext(pdftotext: str, pdf: Path, mode: str, out: Path) -> list[str]:
    subprocess.run([pdftotext, mode, "-enc", "UTF-8", str(pdf), str(out)], check=True)
    pages = out.read_text(encoding="utf-8").split("\f")
    # pdftotext kết thúc mỗi trang bằng \f, nên phần tử cuối sau khi tách là chuỗi rỗng.
    if pages and not pages[-1].strip():
        pages.pop()
    return pages


def grab_layout(lines: list[str], label_re: str) -> str | None:
    """Giá trị đầu tiên sau nhãn ở cột trái của bản -layout."""
    for line in lines:
        m = re.match(r"^\s*" + label_re + r"\s+(?:g|KCal|KJ|mg)?\s*" + NUM + r"(?:\s|$)", line)
        if m:
            return m.group(m.lastindex)
    return None


def parse_layout(pages: list[str]) -> tuple[list[dict], list[tuple]]:
    recs, problems = [], []
    for pdf_page, page in enumerate(pages, start=1):
        lines = [line.rstrip() for line in page.splitlines() if line.strip()]
        if not lines or "Vietnamese)" not in lines[0]:
            continue
        m_name = re.search(r"\(\s*Vietnamese\):?\s*(.+?)\s{2,}ST\S*:\s*(\d+)", lines[0])
        m_en = re.search(r"\(English\):\s*(.+?)\s{2,}\S+\s*s\S*:\s*(\d{4,5})", lines[1]) if len(lines) > 1 else None
        m_waste = re.search(r"\(%\):\s*" + NUM, lines[2]) if len(lines) > 2 else None
        if not (m_name and m_en):
            problems.append((pdf_page, "header"))
            continue
        name, unknown = tcvn3_to_unicode(m_name.group(1).strip())
        kj = None
        for line in lines:
            mm = re.match(r"^\s{10,}KJ\s+" + NUM, line)
            if mm:
                kj = mm.group(1)
                break
        code = int(m_en.group(2))
        recs.append({
            "pdf_page": pdf_page,
            "printed_page": int(lines[-1]) if re.fullmatch(r"\s*\d+\s*", lines[-1]) else None,
            "stt": int(m_name.group(2)),
            "code": code,
            "group": code // 1000,
            "name_vi": name.strip(),
            "name_unknown_chars": unknown,
            "waste_pct": to_number(m_waste.group(1)) if m_waste else None,
            "water_g": to_number(grab_layout(lines, r"Nước \(Water \)")),
            "kcal": to_number(grab_layout(lines, r"Năng lượng \(Energy \)\s+KCal")),
            "kj": to_number(kj),
            "protein_g": to_number(grab_layout(lines, r"Protein")),
            "fat_g": to_number(grab_layout(lines, r"Lipid \(Fat\)")),
            "carb_g": to_number(grab_layout(lines, r"Glucid \(Carbohydrate\)")),
            "fiber_g": to_number(grab_layout(lines, r"Celluloza \(Fiber\)")),
            "ash_g": to_number(grab_layout(lines, r"Tro \(Ash\)")),
        })
    return recs, problems


RAW_PATTERNS = {
    "water_g": r"^Nước \(Water ?\) g " + NUM,
    "kcal": r"^Năng lượng \(Energy ?\) KCal " + NUM,
    "kj": r"^KJ " + NUM,
    "protein_g": r"^Protein g " + NUM,
    "fat_g": r"^Lipid \(Fat\) g " + NUM,
    "carb_g": r"^Glucid \(Carbohydrate\) g " + NUM,
    "fiber_g": r"^Celluloza \(Fiber\) g " + NUM,
    "ash_g": r"^Tro \(Ash\) g " + NUM,
    "waste_pct": r"\(%\):\s*" + NUM,
}


def crosscheck_raw(recs: list[dict], raw_pages: list[str]) -> tuple[int, list[str]]:
    """Trích lại độc lập từ bản -raw và so từng trường với bản -layout."""
    compared, mismatches = 0, []
    for rec in recs:
        lines = [line.strip() for line in raw_pages[rec["pdf_page"] - 1].splitlines()]
        code_m = next((re.search(r"M\S* s\S*:\s*(\d{4,5})$", l) for l in lines
                       if re.search(r"M\S* s\S*:\s*\d{4,5}$", l)), None)
        if not code_m or int(code_m.group(1)) != rec["code"]:
            mismatches.append(f"PDF {rec['pdf_page']}: code layout={rec['code']} raw={code_m and code_m.group(1)}")
            continue
        for field, pat in RAW_PATTERNS.items():
            found = next((re.search(pat, l).group(1) for l in lines if re.search(pat, l)), "NOTFOUND")
            raw_value = found if found == "NOTFOUND" else to_number(found)
            compared += 1
            if raw_value != rec[field]:
                mismatches.append(f"PDF {rec['pdf_page']} code {rec['code']} {field}: layout={rec[field]} raw={raw_value}")
    return compared, mismatches


def internal_checks(rec: dict) -> list[str]:
    flags = []
    p, f, c, k = rec["protein_g"], rec["fat_g"], rec["carb_g"], rec["kcal"]
    for key in ("protein_g", "fat_g", "carb_g", "kcal"):
        if rec[key] is None:
            flags.append(f"{key}=-")
    if k is not None:
        atwater = 4 * (p or 0) + 4 * (c or 0) + 9 * (f or 0)
        rec["atwater"] = round(atwater, 1)
        rec["energy_diff_pct"] = round(100 * (k - atwater) / k, 2) if k else None
        if abs(k - atwater) > max(5, 0.05 * k):
            flags.append(f"energy {k:g} vs 4P+4G+9L={atwater:.1f}")
    if rec["kj"] is not None and k is not None and abs(rec["kj"] - k * 4.184) > 5:
        flags.append(f"kJ {rec['kj']:g} != kcal*4.184={k * 4.184:.0f}")
    parts = [rec[key] for key in ("water_g", "protein_g", "fat_g", "carb_g", "fiber_g", "ash_g")]
    if all(v is not None for v in parts) and abs(sum(parts) - 100) > 1.5:
        flags.append(f"water+P+L+G+fiber+ash={sum(parts):.1f}")
    return flags


def capitalize_first(name: str) -> str:
    # TCVN3 không có chữ hoa có dấu nên sách in một số tên bắt đầu bằng chữ thường (ví dụ "ổi").
    return name[:1].upper() + name[1:]


def number(v: float):
    """Ghi số gọn: 344.0 -> 344, 7.9 -> 7.9."""
    return int(v) if float(v).is_integer() else v


def source_ref(rec: dict) -> str:
    ref = f"VTN-FCT 2007, tr.{rec['printed_page']}"
    if rec["waste_pct"] is not None:
        ref += f"; thải bỏ {rec['waste_pct']:g}%"
    return ref


def build_seed(recs_by_code: dict[int, dict]) -> tuple[dict, list[str]]:
    errors, foods, seen = [], [], set()
    for category, codes in SELECTION.items():
        for code in codes:
            if code in seen:
                errors.append(f"mã {code} bị chọn hai lần")
                continue
            seen.add(code)
            rec = recs_by_code.get(code)
            if rec is None:
                errors.append(f"không tìm thấy mã {code}")
                continue
            if rec["group"] not in CATEGORIES[category]:
                errors.append(f"mã {code} (nhóm sách {rec['group']}) không thuộc danh mục {category}")
            missing = [k for k in ("kcal", "protein_g", "fat_g", "carb_g") if rec[k] is None]
            if missing:
                errors.append(f"mã {code} {rec['name_vi']}: thiếu số liệu {missing} (ô '-' trong sách)")
                continue
            if rec["printed_page"] is None:
                errors.append(f"mã {code}: không đọc được trang in")
            exempt = abs(rec["energy_diff_pct"]) > ENERGY_TOLERANCE_PCT
            foods.append({
                "code": code,
                "name": capitalize_first(rec["name_vi"]),
                "category": category,
                "printedPage": rec["printed_page"],
                "pdfPage": rec["pdf_page"],
                "kcal": number(rec["kcal"]),
                "proteinG": number(rec["protein_g"]),
                "fatG": number(rec["fat_g"]),
                "carbsG": number(rec["carb_g"]),
                "wastePct": None if rec["waste_pct"] is None else number(rec["waste_pct"]),
                "sourceRef": source_ref(rec),
                "energyCheckExempt": exempt,
            })
    seed = {
        "source": "vtn_fct_2007",
        "citation": "Viện Dinh dưỡng (2007). Bảng thành phần thực phẩm Việt Nam. Hà Nội: Nhà xuất bản Y học.",
        "unit": "trên 100 g phần ăn được",
        "generatedBy": "tools/vtn_fct/extract_vtn_fct.py",
        "categories": list(SELECTION.keys()),
        "foods": foods,
    }
    return seed, errors


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--pdf", required=True, type=Path, help="Đường dẫn file PDF VTN-FCT 2007 (đặt ngoài repo)")
    parser.add_argument("--pdftotext", default="pdftotext", help="Lệnh hoặc đường dẫn pdftotext (Poppler)")
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT, help="File JSON seed sẽ ghi")
    parser.add_argument("--report", type=Path, help="Ghi thêm báo cáo kiểm tra ra file (tùy chọn)")
    args = parser.parse_args()

    report: list[str] = []

    def say(line: str = "") -> None:
        report.append(line)
        print(line)

    say(f"công cụ: {require_poppler(args.pdftotext)}")
    with tempfile.TemporaryDirectory(prefix="vtn_fct_") as tmp:
        layout_pages = run_pdftotext(args.pdftotext, args.pdf, "-layout", Path(tmp) / "layout.txt")
        raw_pages = run_pdftotext(args.pdftotext, args.pdf, "-raw", Path(tmp) / "raw.txt")

    recs, problems = parse_layout(layout_pages)
    failed = False

    say("== Trích PDF ==")
    say(f"trang PDF: {len(layout_pages)}  trang thực phẩm đọc được: {len(recs)}  lỗi tiêu đề: {len(problems)}")
    by_group: dict[int, int] = {}
    for r in recs:
        by_group[r["group"]] = by_group.get(r["group"], 0) + 1
    say(f"số món theo nhóm sách: {dict(sorted(by_group.items()))}")
    unknown = [r for r in recs if r["name_unknown_chars"]]
    say(f"tên còn ký tự chưa chuyển: {len(unknown)}")
    stts = [r["stt"] for r in recs]
    say(f"STT: {min(stts)}..{max(stts)}  trùng: {len(stts) - len(set(stts))}")
    codes = [r["code"] for r in recs]
    say(f"mã số trùng: {len(codes) - len(set(codes))}  không có trang in: {sum(1 for r in recs if r['printed_page'] is None)}")
    if len(recs) != EXPECTED_FOOD_PAGES or problems or unknown or len(set(stts)) != len(stts) or len(set(codes)) != len(codes):
        failed = True

    say()
    say("== So chéo -layout với -raw ==")
    compared, mismatches = crosscheck_raw(recs, raw_pages)
    say(f"số trường so sánh: {compared}  sai khác: {len(mismatches)}")
    for m in mismatches[:20]:
        say(f"  {m}")
    if mismatches:
        failed = True

    say()
    say("== Kiểm tra nội tại (toàn bộ sách) ==")
    flag_count: dict[str, int] = {}
    for r in recs:
        r["flags"] = internal_checks(r)
        for f in r["flags"]:
            key = f.split(" ")[0].split("=")[0]
            flag_count[key] = flag_count.get(key, 0) + 1
    say(f"số cờ theo loại: {dict(sorted(flag_count.items()))}")
    for r in recs:
        if any(f.startswith(("energy", "kJ")) for f in r["flags"]):
            say(f"  PDF {r['pdf_page']} mã {r['code']} {r['name_vi']}: {'; '.join(r['flags'])}")

    say()
    say("== File seed ==")
    seed, errors = build_seed({r["code"]: r for r in recs})
    for e in errors:
        say(f"  LỖI: {e}")
    if errors:
        failed = True
    counts = {c: sum(1 for f in seed["foods"] if f["category"] == c) for c in seed["categories"]}
    say(f"số món: {len(seed['foods'])} {counts}")
    selected_codes = {f["code"] for f in seed["foods"]}
    diffs = [abs(r["energy_diff_pct"]) for r in recs if r["code"] in selected_codes]
    if diffs:
        say(f"lệch năng lượng |%| so với 4P+4G+9L: lớn nhất {max(diffs):.2f}  trung bình {sum(diffs) / len(diffs):.2f}")
    say(f"món miễn kiểm tra năng lượng (> {ENERGY_TOLERANCE_PCT:g}%): {[f['code'] for f in seed['foods'] if f['energyCheckExempt']]}")
    say(f"món không có tỷ lệ thải bỏ: {[(f['code'], f['name']) for f in seed['foods'] if f['wastePct'] is None]}")

    if failed:
        say()
        say("KẾT QUẢ: LỖI, không ghi file seed.")
        exit_code = 1
    else:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        with open(args.out, "w", encoding="utf-8", newline="\n") as fh:
            json.dump(seed, fh, ensure_ascii=False, indent=2)
            fh.write("\n")
        say()
        say(f"KẾT QUẢ: OK, đã ghi {len(seed['foods'])} món vào {args.out.name}")
        exit_code = 0

    if args.report:
        args.report.write_text("\n".join(report) + "\n", encoding="utf-8")
    return exit_code


if __name__ == "__main__":
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    sys.exit(main())
