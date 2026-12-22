#!/usr/bin/env python3
"""Static cross-check of the EF Core model against the Chapter 2 data dictionary.

Checks:
  1. every dictionary table/column (tables 9 to 12) exists in an entity class
  2. every foreign key property has a navigation and a configured relationship
  3. seed ids are unique per table, seed junction rows reference existing rows
  4. braces/parentheses are balanced in every .cs file, files have BOM + CRLF, decimals carry the m suffix
Usage: python3 tools/verify_model.py [--dict PATH_TO_CHAPTER_MD]
"""
import argparse, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
WEB = os.path.dirname(HERE)
REPO = os.path.dirname(WEB)
DEFAULT_DICT = os.path.join(REPO, "..", "obsidian", "capstone", "our whole fucking proposed chapter 1-2.md")
ENT = os.path.join(WEB, "Data", "Entities")

# dictionary table -> entity class (Identity replaces AppRole/AppUsers)
TABLE_TO_CLASS = {"AppRole": "AppRole", "AppUsers": "AppUser"}
# dictionary column -> property name when Identity renames or supplies it
IDENTITY_FIELDS = {
    "AppRole": {"RoleId": "Id", "RoleName": "Name"},
    "AppUsers": {"Id": "Id", "UserName": "UserName", "Email": "Email", "RoleId": None},  # RoleId: via AppUserRoles
}
IDENTITY_BASE = {"Id", "UserName", "Email", "Name"}

errors, notes = [], []


def err(m):
    errors.append(m)


def read(p):
    return open(p, encoding="utf-8-sig").read()


def props_of(cls):
    p = os.path.join(ENT, cls + ".cs")
    if not os.path.exists(p):
        return None
    return re.findall(r"public\s+[\w<>?,\s]+?\s+(\w+)\s*\{\s*get;", read(p))


def parse_dictionary(path):
    rows = []
    text = read(path)
    start = text.index("**Data Dictionary/Database Schema**")
    end = text.index("### 2.9.2")
    for line in text[start:end].splitlines():
        m = re.match(r"^\|([A-Za-z]+)\|([^|]+)\|([^|]*)\|([^|]*)\|$", line)
        if not m or m.group(1) in ("Table",):
            continue
        for f in m.group(2).split(","):
            rows.append((m.group(1), f.strip()))
    return rows


def check_dictionary(path):
    rows = parse_dictionary(path)
    tables = {}
    for t, f in rows:
        tables.setdefault(t, []).append(f)
    print("dictionary: %d tables, %d columns" % (len(tables), len(rows)))
    for t, fields in tables.items():
        cls = TABLE_TO_CLASS.get(t, t)
        props = props_of(cls)
        if props is None:
            err("no entity class for dictionary table " + t)
            continue
        for f in fields:
            if t in IDENTITY_FIELDS and f in IDENTITY_FIELDS[t]:
                mapped = IDENTITY_FIELDS[t][f]
                if mapped is None or mapped in IDENTITY_BASE:
                    continue
            if f not in props:
                err("%s.%s missing from %s.cs" % (t, f, cls))
    erd_tables = ["AccessLog", "ActivityLevel", "Allergy", "AppRole", "AppUsers", "FoodAllergen", "FoodCategory", "FoodIngredient", "FoodItem", "FoodNutrient", "FoodSource", "HealthCondition", "Ingredient", "IntakeLog", "MealPlan", "MealPlanDetail", "MealType", "Nutrient", "PriceHistory", "ProgressLog", "SwapHistory", "UserAllergy", "UserHealthCondition", "UserProfile"]
    for t in erd_tables:
        if t not in tables:
            err("ERD table not in dictionary: " + t)


def check_relationships():
    ctx = read(os.path.join(WEB, "Data", "AppDbContext.cs"))
    # entity -> {fk prop: nav prop}
    cfg = {}
    for m in re.finditer(r"builder\.Entity<(\w+)>\(e =>\s*\{(.*?)\n        \}\);", ctx, re.S):
        ent, body = m.group(1), m.group(2)
        for r in re.finditer(r"HasOne\(x => x\.(\w+)\)\s*\.With(?:One|Many)\([^)]*\)\s*\.HasForeignKey(?:<\w+>)?\(x => x\.(\w+)\)", body):
            cfg.setdefault(ent, {})[r.group(2)] = r.group(1)
    count = 0
    for fn in sorted(os.listdir(ENT)):
        cls = fn[:-3]
        if cls in ("AppUser", "AppRole"):
            continue
        text = read(os.path.join(ENT, fn))
        props = re.findall(r"public\s+([\w<>?,]+)\s+(\w+)\s*\{\s*get;", text)
        names = [n for _, n in props]
        key = names[0]
        key2 = {"UserHealthCondition": "ConditionId", "UserAllergy": "AllergyId", "FoodNutrient": "NutrientId", "FoodIngredient": "IngredientId", "FoodAllergen": "AllergyId"}.get(cls)
        fks = [n for t, n in props if (n.endswith("Id") or n == "UpdatedBy") and t in ("int", "int?") and n != key or n == key2]
        if cls in ("UserHealthCondition", "UserAllergy", "FoodNutrient", "FoodIngredient", "FoodAllergen"):
            fks = [n for t, n in props if n.endswith("Id")]
        for fk in fks:
            count += 1
            nav = cfg.get(cls, {}).get(fk)
            if not nav:
                err("%s.%s has no HasOne/HasForeignKey relationship in AppDbContext" % (cls, fk))
            elif nav not in names:
                err("%s.%s relationship uses navigation %s which is not declared" % (cls, fk, nav))
    for ent, d in cfg.items():
        for fk in d:
            p = props_of(ent)
            if p is None or fk not in p:
                err("configured FK %s.%s does not exist" % (ent, fk))
    print("relationships: %d foreign keys checked" % count)
    # composite keys / unique indexes present
    for needle in ["HasKey(x => new { x.ProfileId, x.ConditionId })", "HasKey(x => new { x.ProfileId, x.AllergyId })", "HasKey(x => new { x.FoodId, x.NutrientId })", "HasKey(x => new { x.FoodId, x.IngredientId })", "HasKey(x => new { x.FoodId, x.AllergyId })", "HasIndex(x => new { x.UserId, x.LogDate }).IsUnique()"]:
        if needle not in ctx:
            err("AppDbContext missing: " + needle)
    # every entity has a ToTable
    for fn in os.listdir(ENT):
        cls = fn[:-3]
        if cls in ("AppUser", "AppRole"):
            continue
        if not re.search(r'builder\.Entity<%s>\(e =>\s*\{\s*e\.ToTable\("%s"' % (cls, cls), ctx):
            err("ToTable(\"%s\") not configured" % cls)
        if "DbSet<%s>" % cls not in ctx:
            err("no DbSet for " + cls)


def seed_rows(text, cls):
    return re.findall(r"new\(\) \{ ([^}]*) \}", text) if cls is None else None


def check_seed():
    look = read(os.path.join(WEB, "Data", "Seed", "LookupSeed.cs"))
    food = read(os.path.join(WEB, "Data", "Seed", "FoodSeed.cs"))

    def block(text, name):
        m = re.search(r"%s\s*=\s*\{(.*?)\n    \};" % name, text, re.S)
        return m.group(1) if m else ""

    ids = {}
    for name, idf in [("ActivityLevels", "ActivityLevelId"), ("HealthConditions", "ConditionId"), ("Allergies", "AllergyId"), ("MealTypes", "MealTypeId"), ("FoodCategories", "CategoryId"), ("FoodSources", "SourceId"), ("Nutrients", "NutrientId")]:
        found = re.findall(idf + r" = (\d+)", block(look, name))
        if not found:
            err("no seed rows for " + name)
        if len(found) != len(set(found)):
            err("duplicate ids in " + name)
        ids[name] = set(found)
    fi = block(food, "FoodItems")
    foods = re.findall(r"FoodId = (\d+)", fi)
    if len(foods) != len(set(foods)):
        err("duplicate FoodId in FoodItems")
    names = re.findall(r'Name = "((?:[^"\\]|\\.)*)"', fi)
    if len(names) != len(set(names)):
        err("duplicate food names in seed")
    for m in re.finditer(r"CategoryId = (\d+)", fi):
        if m.group(1) not in ids["FoodCategories"]:
            err("FoodItem seed references missing CategoryId " + m.group(1))
    for m in re.finditer(r"SourceId = (\d+)", fi):
        if m.group(1) not in ids["FoodSources"]:
            err("FoodItem seed references missing SourceId " + m.group(1))
    for m in re.finditer(r'DataMethod = "(\w+)"', fi):
        if m.group(1) not in ("Direct", "Computed", "Estimate"):
            err("bad DataMethod " + m.group(1))
    fnb = block(food, "FoodNutrients")
    pairs = re.findall(r"FoodId = (\d+), NutrientId = (\d+), AmountPerServing = ([\d.]+)m", fnb)
    if len(pairs) != len(set((a, b) for a, b, _ in pairs)):
        err("duplicate FoodNutrient keys")
    for a, b, _ in pairs:
        if a not in set(foods):
            err("FoodNutrient references missing food " + a)
        if b not in ids["Nutrients"]:
            err("FoodNutrient references missing nutrient " + b)
    for f in foods:
        c = sum(1 for a, _, _ in pairs if a == f)
        if c != len(ids["Nutrients"]):
            err("food %s has %d nutrient rows, expected %d" % (f, c, len(ids["Nutrients"])))
    fab = block(food, "FoodAllergens")
    ap = re.findall(r"FoodId = (\d+), AllergyId = (\d+)", fab)
    if len(ap) != len(set(ap)):
        err("duplicate FoodAllergen keys")
    for a, b in ap:
        if a not in set(foods):
            err("FoodAllergen references missing food " + a)
        if b not in ids["Allergies"]:
            err("FoodAllergen references missing allergy " + b)
    print("seed: %d foods, %d FoodNutrient, %d FoodAllergen, lookups %s" % (len(foods), len(pairs), len(ap), {k: len(v) for k, v in ids.items()}))


def strip_cs(text):
    text = re.sub(r'"(?:[^"\\\n]|\\.)*"', '""', text)
    text = re.sub(r"//[^\n]*", "", text)
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    return text


def check_files():
    n = 0
    for root, dirs, files in os.walk(WEB):
        dirs[:] = [d for d in dirs if d not in ("bin", "obj", "wwwroot", "Views")]
        for f in files:
            if not f.endswith(".cs"):
                continue
            p = os.path.join(root, f)
            raw = open(p, "rb").read()
            n += 1
            rel = os.path.relpath(p, WEB)
            if not raw.startswith(b"\xef\xbb\xbf"):
                err(rel + ": missing UTF-8 BOM")
            if b"\n" in raw.replace(b"\r\n", b""):
                err(rel + ": has LF-only line endings")
            t = strip_cs(raw.decode("utf-8-sig"))
            for o, c in ("{}", "()", "[]"):
                if t.count(o) != t.count(c):
                    err("%s: unbalanced %s%s (%d vs %d)" % (rel, o, c, t.count(o), t.count(c)))
            # entity and seed money/nutrient values are decimal; elsewhere (nutrition, planner) doubles are normal
            if rel.replace("\\", "/").startswith("Data/") and re.search(r"=\s*-?\d+\.\d+(?![\dm])", t):
                err(rel + ": decimal literal without m suffix")
    print("files: %d .cs files checked" % n)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dict", default=DEFAULT_DICT)
    a = ap.parse_args()
    check_dictionary(a.dict)
    check_relationships()
    check_seed()
    check_files()
    if errors:
        print("\nFAILED, %d problem(s):" % len(errors))
        for e in errors:
            print("  - " + e)
        sys.exit(1)
    print("\nOK, no problems found")


if __name__ == "__main__":
    main()
