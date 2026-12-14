from argparse import ArgumentParser
from collections import Counter
from pathlib import Path
from xml.etree import ElementTree

from openpyxl import Workbook, load_workbook
from openpyxl.cell.cell import ILLEGAL_CHARACTERS_RE
from openpyxl.styles import Alignment, Font, PatternFill
from openpyxl.utils import get_column_letter


def format_sheet(sheet, widths):
    sheet.freeze_panes = "A2"
    sheet.auto_filter.ref = sheet.dimensions
    for index, width in enumerate(widths, 1):
        sheet.column_dimensions[get_column_letter(index)].width = width
    for cell in sheet[1]:
        cell.fill = PatternFill("solid", fgColor="17365D")
        cell.font = Font(color="FFFFFF", bold=True)


def export_suite(workbook, title, path):
    sheet = workbook.create_sheet(title)
    sheet.append(["Ca kiểm thử", "Kết quả", "Thời lượng (giây)", "Chi tiết lỗi"])
    results, counts, finished = [], Counter(), ""
    if path.is_file():
        root = ElementTree.parse(path).getroot()
        results = root.findall(".//{*}UnitTestResult")
        times = root.find("{*}Times")
        if times is not None:
            finished = times.get("finish", "")

    for result in sorted(results, key=lambda item: item.get("testName", "")):
        outcome = result.get("outcome", "")
        status = {"Passed": "PASS", "Failed": "FAIL", "NotExecuted": "SKIP",
                  "Skipped": "SKIP"}.get(outcome, outcome or "UNKNOWN")
        counts[status] += 1
        hours, minutes, seconds = result.get("duration", "00:00:00").split(":")
        duration = int(hours) * 3600 + int(minutes) * 60 + float(seconds)
        error = result.findtext(".//{*}ErrorInfo/{*}Message") or ""
        sheet.append([result.get("testName", ""), status, duration, ILLEGAL_CHARACTERS_RE.sub("", error)])
        name, marker, elapsed, details = sheet[sheet.max_row]
        for cell in (name, marker, details):
            cell.data_type = "s"
            cell.alignment = Alignment(vertical="top", wrap_text=True)
        elapsed.number_format = "0.000"
        tint = {"PASS": "DCFCE7", "FAIL": "FEE2E2"}.get(status, "FEF3C7")
        marker.fill = PatternFill("solid", fgColor=tint)

    format_sheet(sheet, [78, 16, 22, 90])
    total = len(results)
    other = total - counts["PASS"] - counts["FAIL"] - counts["SKIP"]
    return [title, total, counts["PASS"], counts["FAIL"], counts["SKIP"], other, finished,
            "Có kết quả" if total else "Không có kết quả TRX"]


def main():
    parser = ArgumentParser(description="Export Selenium and backend unit test results from TRX")
    parser.add_argument("results_dir", type=Path)
    args = parser.parse_args()

    workbook = Workbook()
    summary = workbook.active
    summary.title = "Tổng quan"
    summary.append(["Bộ kiểm thử", "Tổng", "PASS", "FAIL", "SKIP", "Khác", "Kết thúc (TRX)", "Trạng thái báo cáo"])
    suites = [
        export_suite(workbook, "Frontend Selenium", args.results_dir / "ui.trx"),
        export_suite(workbook, "Backend Unit", args.results_dir / "unit.trx"),
    ]
    for row in suites:
        summary.append(row)
    format_sheet(summary, [25, 10, 10, 10, 10, 10, 39, 28])

    output = args.results_dir / "Ket-qua-kiem-thu.xlsx"
    workbook.save(output)
    verified = load_workbook(output, read_only=True)
    try:
        for title, total, *_ in suites:
            assert verified[title].max_row == total + 1
    finally:
        verified.close()
    print(output)
    return 0 if all(row[1] > 0 and row[1] == row[2] for row in suites) else 1


if __name__ == "__main__":
    raise SystemExit(main())
