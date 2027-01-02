#!/usr/bin/env python3
"""Create an importable Ventas Granja SQLite backup with synthetic guides."""

from __future__ import annotations

import argparse
import json
import random
import sqlite3
import uuid
from datetime import date, datetime, timedelta, timezone
from pathlib import Path


CUSTOMERS = [
    "Astorga",
    "Benito",
    "Billy",
    "Chayo",
    "Miguel Chiara",
    "David Gutierrez",
    "Dink7",
    "Elvira",
    "Emilio",
    "Gavilán",
    "Jhon Lopez",
    "José Luis Cuadros",
    "Juan Acuña (Coracora)",
    "Juan Carlos Acuña (Nazca)",
    "Kevin",
    "Maicol Ríos",
    "Marcelino Yapuchura",
    "María García",
    "Miguel Ríos",
    "Nicolás Castro",
    "Ober",
    "Orlando García",
    "Robert Carbajal",
    "Romell",
    "Aldo",
    "Granjas Amazónicas",
]

PAYMENT_METHODS = ["Efectivo", "Yape", "BCP NC", "BCP Huevos", "Caja Ica", "Otro"]
SEX_COMBINATIONS = [
    (["Machos"], 22),
    (["Hembras"], 22),
    (["Mixto"], 14),
    (["Machos", "Hembras"], 20),
    (["Machos", "Mixto"], 7),
    (["Hembras", "Mixto"], 7),
    (["Machos", "Hembras", "Mixto"], 8),
]


def rounded(value: float, digits: int = 2) -> float:
    return round(value + 1e-10, digits)


def build_cycle_lengths(rng: random.Random, count: int, total_days: int) -> list[int]:
    lengths = [rng.randint(7, 14) for _ in range(count)]
    while sum(lengths) < total_days:
        candidates = [index for index, length in enumerate(lengths) if length < 14]
        lengths[rng.choice(candidates)] += 1
    while sum(lengths) > total_days:
        candidates = [index for index, length in enumerate(lengths) if length > 7]
        lengths[rng.choice(candidates)] -= 1
    assert sum(lengths) == total_days
    assert all(7 <= length <= 14 for length in lengths)
    return lengths


def date_offsets(count: int, duration: int) -> list[int]:
    if count == 1:
        return [0]
    return [round(index * (duration - 1) / (count - 1)) for index in range(count)]


def empty_weight() -> dict:
    return {
        "SectionId": str(uuid.uuid4()),
        "PricePerKg": 0,
        "TotalBaskets": 0,
        "BirdsPerBasket": 8,
        "TotalBirdsOverride": None,
        "Taras": [],
        "Tandas": [],
    }


def make_section(
    rng: random.Random,
    sex: str,
    cycle_day: int,
    cycle_duration: int,
    cycle_number: int,
) -> tuple[dict, float, float]:
    section_id = str(uuid.uuid4())
    baskets = rng.randint(24, 58)
    birds_per_basket = rng.choice([7, 8, 8, 9, 10])
    tare_count = rng.randint(3, 11)
    tare_rows = [
        {"Number": index + 1, "WeightKg": rounded(rng.uniform(2.55, 3.35), 1), "Birds": 0}
        for index in range(tare_count)
    ]
    total_tare = sum(row["WeightKg"] for row in tare_rows)

    base_weight = {"Machos": 1.52, "Hembras": 1.38, "Mixto": 1.46}[sex]
    cycle_growth = {"Machos": 0.76, "Hembras": 0.61, "Mixto": 0.68}[sex]
    life_fraction = cycle_day / max(1, cycle_duration - 1)
    average_per_bird = base_weight + cycle_growth * life_fraction + rng.uniform(-0.09, 0.09)
    average_per_bird = max(1.15, average_per_bird)
    price = rounded(rng.uniform(3.75, 6.15))
    gross_rows = []
    batch_index = 0
    remaining = baskets
    while remaining > 0:
        batch_baskets = min(5, remaining)
        batch_tare = total_tare * batch_baskets / baskets
        birds = batch_baskets * birds_per_basket
        batch_average = average_per_bird + rng.uniform(-0.04, 0.04)
        gross = batch_average * birds + batch_tare
        gross_rows.append(
            {
                "Number": batch_index + 1,
                "BasketCount": batch_baskets,
                "GrossKg": rounded(gross, 1),
            }
        )
        batch_index += 1
        remaining -= batch_baskets

    section = {
        "SectionId": section_id,
        "PricePerKg": price,
        "TotalBaskets": baskets,
        "BirdsPerBasket": birds_per_basket,
        "TotalBirdsOverride": None,
        "Taras": tare_rows,
        "Tandas": gross_rows,
    }
    actual_net = sum(row["GrossKg"] for row in gross_rows) - total_tare
    section_sale = actual_net * price
    actual_average = actual_net / max(1, baskets * birds_per_basket)
    return section, section_sale, actual_average


def make_guide(
    rng: random.Random,
    sequence: int,
    sale_date: date,
    galpon_names: list[str],
    cycle_day: int,
    cycle_duration: int,
    cycle_number: int,
) -> dict:
    customer = CUSTOMERS[(sequence - 1) % len(CUSTOMERS)]
    galpones = []
    section_rows: list[tuple[str, str, dict, float, float]] = []
    section_targets = {
        "Machos": "MachoSections",
        "Hembras": "HembraSections",
        "Mixto": "MixtoSections",
    }
    for galpon_name in galpon_names:
        galpon = {
            "Name": galpon_name,
            "Machos": empty_weight(),
            "Hembras": empty_weight(),
            "MachoSections": [],
            "HembraSections": [],
            "Mixtos": empty_weight(),
            "MixtoSections": [],
            "HasExplicitSections": True,
        }
        selected_sexes, _ = rng.choices(
            SEX_COMBINATIONS, weights=[weight for _, weight in SEX_COMBINATIONS], k=1
        )[0]
        for sex in selected_sexes:
            sections_for_sex = 2 if rng.random() < 0.12 else 1
            for _ in range(sections_for_sex):
                section, sale, average = make_section(
                    rng, sex, cycle_day, cycle_duration, cycle_number
                )
                galpon[section_targets[sex]].append(section)
                section_rows.append((galpon_name, sex, section, sale, average))
        galpones.append(galpon)

    sale_total = sum(row[3] for row in section_rows)
    net_total = sum(
        sum(batch["GrossKg"] for batch in section["Tandas"])
        - sum(tare["WeightKg"] for tare in section["Taras"])
        for _, _, section, _, _ in section_rows
    )
    birds_total = sum(
        section["TotalBaskets"] * section["BirdsPerBasket"]
        for _, _, section, _, _ in section_rows
    )
    guide_average_price = sale_total / max(0.01, net_total)
    guide_average_weight = sum(
        average * section["TotalBaskets"] * section["BirdsPerBasket"]
        for _, _, section, _, average in section_rows
    ) / max(1, birds_total)

    individual_discounts = rng.random() < 0.5
    adjustments: list[dict] = []
    if rng.random() < 0.83:
        types = rng.sample(["Buche", "Reposición", "Cargo", "Desc."], k=rng.randint(1, 4))
        for adjustment_type in types:
            targets = rng.sample(section_rows, k=1) if individual_discounts else [("", "", {}, 0, guide_average_weight)]
            for galpon_name, sex, section, _, section_average in targets:
                is_individual = individual_discounts
                if adjustment_type == "Buche":
                    birds = section["TotalBaskets"] * section["BirdsPerBasket"] if is_individual else birds_total
                    adjustment = {
                        "Quantity": birds,
                        "KgPerUnit": rounded(rng.uniform(0.045, 0.12), 2),
                        "ManualAmount": 0,
                        "IsAmountOverridden": False,
                    }
                elif adjustment_type == "Reposición":
                    adjustment = {
                        "Quantity": rng.randint(3, 18),
                        "KgPerUnit": rounded(max(0.8, section_average + rng.uniform(-0.08, 0.12)), 2),
                        "ManualAmount": 0,
                        "IsAmountOverridden": False,
                    }
                else:
                    adjustment = {
                        "Quantity": 0,
                        "KgPerUnit": 0,
                        "ManualAmount": rounded(rng.uniform(18, 240), 2),
                        "IsAmountOverridden": True,
                    }
                adjustments.append(
                    {
                        "Type": adjustment_type,
                        "Galpon": galpon_name if is_individual else "",
                        "Sex": sex if is_individual else "",
                        "SectionId": section["SectionId"] if is_individual else str(uuid.UUID(int=0)),
                        "SectionTitle": f"{galpon_name} · {sex}" if is_individual else "General",
                        "IsIndividual": is_individual,
                        "IsQuantityOverridden": False,
                        "IsKgPerUnitOverridden": False,
                        "IsAmountOverridden": adjustment["IsAmountOverridden"],
                        "Quantity": adjustment["Quantity"],
                        "KgPerUnit": adjustment["KgPerUnit"],
                        "ManualAmount": adjustment["ManualAmount"],
                        "Reason": "",
                    }
                )

    discounts_total = 0.0
    cargo_total = 0.0
    for item in adjustments:
        if item["IsAmountOverridden"]:
            amount = item["ManualAmount"]
        elif item["IsIndividual"]:
            target = next(section for _, _, section, _, _ in section_rows if section["SectionId"] == item["SectionId"])
            price = target["PricePerKg"]
            amount = item["Quantity"] * item["KgPerUnit"] * price
        else:
            amount = item["Quantity"] * item["KgPerUnit"] * guide_average_price
        if item["Type"] == "Cargo":
            cargo_total += amount
        else:
            discounts_total += amount

    individual_payments = rng.random() < 0.5
    payments = []
    if rng.random() < 0.94:
        payment_count = rng.randint(1, 3)
        methods = rng.sample(PAYMENT_METHODS, k=payment_count)
        amount_to_pay = max(0.0, sale_total - discounts_total + cargo_total) * rng.uniform(0.28, 1.02)
        weights = [rng.uniform(0.5, 1.5) for _ in methods]
        weight_total = sum(weights)
        allocated = 0.0
        payment_targets = rng.choices(section_rows, k=payment_count) if individual_payments else [None] * payment_count
        for index, (method, share) in enumerate(zip(methods, weights)):
            amount = rounded(amount_to_pay - allocated if index == payment_count - 1 else amount_to_pay * share / weight_total, 2)
            allocated += amount
            target = payment_targets[index]
            payments.append(
                {
                    "Method": method,
                    "Amount": amount,
                    "AmountExpression": "",
                    "IsIndividual": individual_payments,
                    "Galpon": target[0] if target else "",
                    "Sex": target[1] if target else "",
                    "SectionId": target[2]["SectionId"] if target else str(uuid.UUID(int=0)),
                }
            )

    guide_id = str(uuid.uuid4())
    return {
        "Id": guide_id,
        "GuideNumber": f"SYN-{sequence:04d}",
        "CustomerName": customer,
        "Date": sale_date.isoformat(),
        "Galpones": galpones,
        "Adjustments": adjustments,
        "Payments": payments,
        "SectionDiscountMode": individual_discounts,
        "IndividualPaymentMode": individual_payments,
        "PricesCopiedFromMachos": False,
        "IsConfirmed": True,
    }


def build_guides(seed: int = 12027) -> tuple[list[dict], list[dict]]:
    rng = random.Random(seed)
    total_guides = 1000
    total_days = 365
    cycle_count = 40
    c_cycle_index = 20
    cycle_lengths = build_cycle_lengths(rng, cycle_count - 1, total_days - 14)
    cycle_lengths.insert(c_cycle_index, 14)

    guides: list[dict] = []
    cycle_report: list[dict] = []
    cursor = date(2026, 1, 1)
    sequence = 1
    c_code_pairs = [
        (f"{index * 2 + 1}C", f"{index * 2 + 2}C") for index in range(6)
    ]

    for cycle_index, duration in enumerate(cycle_lengths):
        guide_count = total_guides // cycle_count
        cycle_number = cycle_index + 1
        galpon_number = cycle_index % 12 + 1
        normal_names = [f"{galpon_number}A", f"{galpon_number}B"]
        offsets = date_offsets(guide_count, duration)
        c_replacements = {}
        if cycle_index == c_cycle_index:
            for pair_index, (first_code, second_code) in enumerate(c_code_pairs):
                first_offset, second_offset = pair_index, pair_index + 7
                first_guide_index = next(index for index, value in enumerate(offsets) if value == first_offset)
                second_guide_index = next(index for index, value in enumerate(offsets) if value == second_offset)
                c_replacements[first_guide_index] = [first_code, second_code]
                c_replacements[second_guide_index] = [first_code, second_code]

        for guide_index, offset in enumerate(offsets):
            galpon_names = c_replacements.get(guide_index, normal_names)
            guides.append(
                make_guide(
                    rng,
                    sequence,
                    cursor + timedelta(days=offset),
                    list(galpon_names),
                    offset,
                    duration,
                    cycle_number,
                )
            )
            sequence += 1

        cycle_report.append(
            {
                "galpones": normal_names,
                "inicio": cursor,
                "fin": cursor + timedelta(days=duration - 1),
                "dias": duration,
                "guias": guide_count,
                "ciclo_C": cycle_index == c_cycle_index,
            }
        )
        cursor += timedelta(days=duration)

    all_galpon_codes = {
        galpon["Name"] for guide in guides for galpon in guide["Galpones"]
    }
    c_appearances = sum(
        1 for guide in guides for galpon in guide["Galpones"] if galpon["Name"].endswith("C")
    )
    c_code_counts = {
        f"{number}C": sum(
            1 for guide in guides for galpon in guide["Galpones"] if galpon["Name"] == f"{number}C"
        )
        for number in range(1, 13)
    }
    assert len(guides) == total_guides
    assert len(all_galpon_codes) == 36
    assert all(len(guide["Galpones"]) == 2 for guide in guides)
    assert c_appearances == 24
    assert all(count == 2 for count in c_code_counts.values())
    return guides, cycle_report


def write_database(path: Path, guides: list[dict], force: bool) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    if path.exists() and not force:
        raise FileExistsError(f"{path} ya existe. Usa --force para reemplazarlo.")
    if path.exists():
        path.unlink()

    with sqlite3.connect(path) as connection:
        connection.execute("PRAGMA journal_mode=DELETE")
        connection.executescript(
            """
            CREATE TABLE guides (
                id TEXT PRIMARY KEY,
                guide_number TEXT NULL UNIQUE,
                status TEXT NOT NULL,
                payload_json TEXT NOT NULL,
                updated_utc TEXT NOT NULL
            );
            CREATE TABLE app_settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            """
        )
        updated = datetime.now(timezone.utc).isoformat(timespec="microseconds")
        connection.executemany(
            "INSERT INTO guides (id, guide_number, status, payload_json, updated_utc) VALUES (?, ?, 'confirmed', ?, ?)",
            [
                (
                    guide["Id"],
                    guide["GuideNumber"],
                    json.dumps(guide, ensure_ascii=False, separators=(",", ":")),
                    updated,
                )
                for guide in guides
            ],
        )


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--output",
        type=Path,
        default=Path(__file__).resolve().parents[1] / "artifacts" / "VentasGranja-DatosSinteticos-1000.db",
    )
    parser.add_argument("--force", action="store_true", help="reemplaza el archivo de salida si existe")
    args = parser.parse_args()

    guides, cycles = build_guides()
    write_database(args.output.resolve(), guides, args.force)
    total_appearances = sum(len(guide["Galpones"]) for guide in guides)
    c_appearances = sum(
        1 for guide in guides for galpon in guide["Galpones"] if galpon["Name"].endswith("C")
    )
    all_galpon_codes = {
        galpon["Name"] for guide in guides for galpon in guide["Galpones"]
    }
    print(f"Base creada: {args.output.resolve()}")
    print(f"Guías confirmadas: {len(guides)}")
    print(f"Clientes únicos: {len({guide['CustomerName'] for guide in guides})}/{len(CUSTOMERS)}")
    print(f"Galpones presentes: {len(all_galpon_codes)}/36 (1A–12C)")
    print(f"Apariciones de galpones C: {c_appearances}/{total_appearances} = {100 * c_appearances / total_appearances:.1f}%")
    print(f"Duración de ciclos: {min(cycle['dias'] for cycle in cycles)}–{max(cycle['dias'] for cycle in cycles)} días")
    print(f"Rango de fechas: {min(guide['Date'] for guide in guides)} – {max(guide['Date'] for guide in guides)}")


if __name__ == "__main__":
    main()
