"""Sinh file seed USDA (SmartMacro.Api/Data/Seed/usda_foods.json) từ bản xuất bảng foods.

Đầu vào là bản xuất các dòng source='usda' của bảng foods trong DB cũ SmartMacroEngine (CSV có dòng tiêu đề),
cùng bảng food_categories (CSV hoặc TSV có tiêu đề category_id, category_name) nếu bản xuất chỉ có category_id.
Hai file này nằm NGOÀI repo và không được commit. Script chỉ dùng thư viện chuẩn của Python.

Nguồn gốc bộ USDA (bộ dữ liệu, phiên bản) CHƯA XÁC ĐỊNH. Mã trong file seed là mã nội bộ SmartMacro
(= food_id trong DB cũ), không phải mã USDA. Xem docs/decisions/0003-usda-reference-foods.md.

Mã thoát 0: mọi kiểm tra qua và file seed đã được ghi. Khác 0: có lỗi, file seed không bị ghi đè.
"""
from __future__ import annotations

import argparse
import csv
import json
import sys
from collections import Counter, defaultdict
from decimal import Decimal, InvalidOperation
from pathlib import Path

SOURCE = "usda"
DEFAULT_OUT = Path("SmartMacro.Api/Data/Seed/usda_foods.json")
CITATION = ("USDA (bộ dữ liệu chưa xác định). Số liệu lấy từ bảng foods (source='usda') "
            "của DB cũ SmartMacroEngine; mã là mã nội bộ SmartMacro, không phải mã USDA.")
SOURCE_REF = "USDA (bộ dữ liệu chưa xác định); mã nội bộ SmartMacro {code}"
ENERGY_TOLERANCE = Decimal("0.10")   # |kcal - (4P + 4G + 9L)| / (4P + 4G + 9L)
DECIMAL_6_2_MAX = Decimal("9999.99")
NAME_MAX = 200        # foods.food_name nvarchar(200)
SOURCE_REF_MAX = 100  # foods.source_ref nvarchar(100)
CATEGORY_MAX = 100    # food_categories.category_name nvarchar(100)
NULLS = {"", "NULL"}

REQUIRED = ["food_id", "food_name", "kcal_per_100g", "protein_g_per_100g", "carbs_g_per_100g",
            "fat_g_per_100g", "fiber_g_per_100g", "source", "created_by"]


class CheckError(Exception):
    pass


def read_table(path: Path) -> list[dict[str, str]]:
    text = path.read_text(encoding="utf-8-sig")
    first = text.splitlines()[0] if text else ""
    delimiter = "\t" if first.count("\t") > first.count(",") else ","
    return list(csv.DictReader(text.splitlines(), delimiter=delimiter))


def clean_name(name: str) -> str:
    """Đổi NBSP và mọi khoảng trắng liên tiếp thành một dấu cách, bỏ khoảng trắng đầu/cuối."""
    return " ".join(name.replace(" ", " ").split())


def match_name(name: str) -> str:
    """Khóa so tên: tên đã làm sạch, không phân biệt hoa thường (khớp cách seeder so)."""
    return clean_name(name).casefold()


def to_decimal(value: str, field: str, food_id: int, nullable: bool = False) -> Decimal | None:
    if value in NULLS:
        if nullable:
            return None
        raise CheckError(f"food_id {food_id}: {field} rỗng/NULL")
    try:
        d = Decimal(value)
    except InvalidOperation as exc:
        raise CheckError(f"food_id {food_id}: {field}='{value}' không phải số") from exc
    if d < 0 or d > DECIMAL_6_2_MAX or d != d.quantize(Decimal("0.01")):
        raise CheckError(f"food_id {food_id}: {field}={value} ngoài decimal(6,2) hoặc âm")
    return d


def json_number(d: Decimal | None) -> int | float | None:
    if d is None:
        return None
    return int(d) if d == d.to_integral_value() else float(d.normalize())


def build(foods_path: Path, categories_path: Path | None, expected_rows: int) -> tuple[dict, list[str]]:
    report: list[str] = []
    say = report.append

    rows = read_table(foods_path)
    header = list(rows[0].keys()) if rows else []
    say(f"cột trong file xuất: {header}")
    missing = [c for c in REQUIRED if c not in header]
    if "category_name" not in header and "category_id" not in header:
        missing.append("category_name hoặc category_id")
    if missing:
        raise CheckError(f"thiếu cột: {missing}")

    category_names: dict[str, str] = {}
    if "category_name" not in header:
        if categories_path is None:
            raise CheckError("file xuất chỉ có category_id: cần --categories (category_id, category_name)")
        for r in read_table(categories_path):
            category_names[r["category_id"].strip()] = r["category_name"].strip()
        say(f"bảng danh mục: {len(category_names)} dòng")

    say(f"số dòng đọc được: {len(rows)}")
    sources = Counter(r["source"] for r in rows)
    if set(sources) != {SOURCE}:
        raise CheckError(f"có dòng source khác '{SOURCE}': {dict(sources)}")

    user_rows = [r["food_id"] for r in rows if r["created_by"] not in NULLS]
    if user_rows:
        say(f"loại {len(user_rows)} dòng do người dùng tạo (created_by khác NULL): {user_rows}")
    rows = [r for r in rows if r["created_by"] in NULLS]
    if len(rows) != expected_rows:
        raise CheckError(f"có {len(rows)} dòng hợp lệ, kỳ vọng {expected_rows}")

    ids = [int(r["food_id"]) for r in rows]
    if len(set(ids)) != len(ids):
        raise CheckError("food_id bị trùng")

    foods = []
    renamed = []
    for r in sorted(rows, key=lambda r: int(r["food_id"])):
        code = int(r["food_id"])
        raw_name = r["food_name"]
        name = clean_name(raw_name)
        if not name or len(name) > NAME_MAX:
            raise CheckError(f"food_id {code}: tên rỗng hoặc dài quá {NAME_MAX}")
        if name != raw_name:
            renamed.append(code)

        if "category_name" in header:
            category = r["category_name"]
        else:
            category = category_names.get(r["category_id"].strip(), "") if r["category_id"] not in NULLS else ""
        category = category.strip()
        if category in NULLS or len(category) > CATEGORY_MAX:
            raise CheckError(f"food_id {code}: danh mục rỗng/không tra được hoặc dài quá {CATEGORY_MAX}")

        kcal = to_decimal(r["kcal_per_100g"], "kcal", code)
        protein = to_decimal(r["protein_g_per_100g"], "protein", code)
        carbs = to_decimal(r["carbs_g_per_100g"], "carbs", code)
        fat = to_decimal(r["fat_g_per_100g"], "fat", code)
        fiber = to_decimal(r["fiber_g_per_100g"], "fiber", code, nullable=True)
        if kcal == 0:
            raise CheckError(f"food_id {code}: kcal = 0")

        atwater = 4 * protein + 4 * carbs + 9 * fat
        deviation = abs(kcal - atwater) / atwater
        source_ref = SOURCE_REF.format(code=code)
        if len(source_ref) > SOURCE_REF_MAX:
            raise CheckError(f"food_id {code}: sourceRef dài quá {SOURCE_REF_MAX}")

        foods.append({
            "code": code,
            "name": name,
            "category": category,
            "kcal": kcal, "proteinG": protein, "fatG": fat, "carbsG": carbs, "fiberG": fiber,
            "sourceRef": source_ref,
            "energyCheckExempt": deviation > ENERGY_TOLERANCE,
            "duplicateOf": None,
            "_deviation": deviation,
        })

    # Nhóm trùng tên: mục chuẩn là mục có mã (food_id) nhỏ nhất; các mục khác trỏ duplicateOf về mã đó.
    groups: dict[str, list[dict]] = defaultdict(list)
    for f in foods:
        groups[match_name(f["name"])].append(f)
    dup_groups = [g for g in groups.values() if len(g) > 1]
    for g in dup_groups:
        canonical = min(g, key=lambda f: f["code"])
        for f in g:
            if f is not canonical:
                f["duplicateOf"] = canonical["code"]

    def values(f: dict) -> tuple:
        return (f["kcal"], f["proteinG"], f["carbsG"], f["fatG"], f["fiberG"])

    say(f"số mục: {len(foods)}  mã {foods[0]['code']}..{foods[-1]['code']}")
    say(f"tên đã làm sạch (NBSP/khoảng trắng): {renamed}")
    cat_counts = Counter(f["category"] for f in foods)
    say(f"danh mục ({len(cat_counts)}): {dict(sorted(cat_counts.items()))}")
    say(f"nhóm trùng tên: {len(dup_groups)}  mục có duplicateOf: {sum(f['duplicateOf'] is not None for f in foods)}"
        f"  mục chuẩn (sẽ chèn vào DB mới): {sum(f['duplicateOf'] is None for f in foods)}")
    differing = [g for g in dup_groups if len({values(f) for f in g}) > 1]
    say(f"nhóm trùng có giá trị khác nhau (chuẩn = mã nhỏ nhất): {len(differing)}")
    for g in sorted(differing, key=lambda g: g[0]["code"]):
        say("  " + " | ".join(
            f"{f['code']}{'*' if f['duplicateOf'] is None else ''}: {'/'.join(str(v) for v in values(f))}"
            for f in sorted(g, key=lambda f: f["code"])) + f"  ({g[0]['name']})")
    say(f"xơ NULL: {sum(f['fiberG'] is None for f in foods)}")
    exempt = [f for f in foods if f["energyCheckExempt"]]
    say(f"lệch năng lượng so với 4P+4G+9L: lớn nhất {max(f['_deviation'] for f in foods) * 100:.2f}%"
        f"  trung bình {sum(f['_deviation'] for f in foods) / len(foods) * 100:.2f}%")
    say(f"miễn kiểm tra năng lượng (> {ENERGY_TOLERANCE * 100:.0f}%): {len(exempt)} {[f['code'] for f in exempt]}")

    seed = {
        "source": SOURCE,
        "citation": CITATION,
        "unit": "trên 100 g",
        "generatedBy": "tools/usda_foods/build_usda_seed.py",
        "categories": sorted(cat_counts, key=str.casefold),
        "foods": [
            {k: (json_number(v) if isinstance(v, Decimal) else v) for k, v in f.items() if not k.startswith("_")}
            for f in foods
        ],
    }
    return seed, report


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--foods", required=True, type=Path, help="CSV xuất bảng foods (source='usda'), có tiêu đề")
    parser.add_argument("--categories", type=Path, help="CSV/TSV bảng food_categories (category_id, category_name)")
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT, help="File JSON seed sẽ ghi")
    parser.add_argument("--expected-rows", type=int, default=377, help="Số dòng hợp lệ kỳ vọng (mặc định 377)")
    parser.add_argument("--report", type=Path, help="Ghi thêm báo cáo kiểm tra ra file (tùy chọn)")
    args = parser.parse_args()

    try:
        seed, report = build(args.foods, args.categories, args.expected_rows)
    except CheckError as exc:
        print(f"LỖI: {exc}. File seed không bị ghi.", file=sys.stderr)
        return 1

    args.out.parent.mkdir(parents=True, exist_ok=True)
    with open(args.out, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(seed, fh, ensure_ascii=False, indent=2)
        fh.write("\n")
    report.append(f"KẾT QUẢ: OK, đã ghi {len(seed['foods'])} mục vào {args.out.name}")

    text = "\n".join(report)
    print(text)
    if args.report:
        args.report.write_text(text + "\n", encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
