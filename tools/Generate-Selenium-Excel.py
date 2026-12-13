from collections import Counter
from pathlib import Path
from argparse import ArgumentParser
from xml.etree import ElementTree as ET
import re

from openpyxl import Workbook, load_workbook
from openpyxl.styles import Alignment, Font, PatternFill
from openpyxl.utils import get_column_letter

parser = ArgumentParser(description="Export the 14 Aurora Selenium results from selenium.trx and evidence.")
parser.add_argument("results_dir", type=Path)
parser.add_argument("test_source", type=Path)
parser.add_argument("--commit", required=True, help="Application revision under test")
args = parser.parse_args()
root, source = args.results_dir, args.test_source
trx = ET.parse(root / "selenium.trx").getroot()
cases = {
    case_id: (name, steps, expected)
    for case_id, name, steps, expected in re.findall(
        r'\[TcFact\("(TC-UI-FE-\d+)", "([^"]+)", Steps = "([^"]+)", Expected = "([^"]+)"\)\]',
        source.read_text(encoding="utf-8-sig"),
    )
}
assert len(cases) == 14
results = {}
for item in trx.findall(".//{*}UnitTestResult"):
    names = item.attrib["testName"]
    found = re.search(r"TC-UI-FE-\d+", names)
    assert found, names
    key = found.group()
    assert key in cases and key not in results, key
    results[key] = item
assert results.keys() == cases.keys(), (results.keys(), cases.keys())

workbook = Workbook()
overview = workbook.active
overview.title = "Tổng quan"
sheet = workbook.create_sheet("14 ca Selenium")
headers = ["Mã ca", "Nhóm", "Chức năng", "Bước thực hiện", "Kết quả mong đợi",
           "Kết quả ghi nhận", "Trạng thái", "Thời lượng (giây)", "Ảnh đầu", "Ảnh cuối", "Nhật ký", "Chi tiết lỗi xUnit"]
sheet.append(headers)
sheet.freeze_panes = "D2"
sheet.auto_filter.ref = "A1:L15"
pass_observed = {
    1: "Đã vào dashboard, hiện nội dung chào mừng và vai trò Khách hàng.",
    2: "Hiện thông báo sai thông tin đăng nhập và vẫn ở /Auth/Login.",
    3: "Hiện mục Đặt phòng lễ tân và ẩn mục Đặt phòng của tôi.",
    4: "Hiện kết quả tìm và giá mỗi đêm.",
    5: "Hiện lỗi ngày trả phải sau ngày nhận. Danh sách kết quả trống.",
    6: "Hiện yêu cầu đăng nhập để đặt phòng.",
    7: "Hiện mã booking và trạng thái giữ phòng.",
    8: "Booking mẫu chuyển từ Chờ thanh toán sang Đã xác nhận.",
    9: "AU-2502 chuyển sang Đang lưu trú.",
    10: "AU-2503 chuyển sang Đã trả phòng.",
    11: "AU-2503 hiển thị 22/12/2026 và 8.400.000 đồng.",
    12: "Booking hiển thị số phòng mới.",
    13: "Phòng 102 chuyển từ Cần dọn sang Trống sạch.",
    14: "Sự cố mới chuyển từ Đang xử lý sang Đã xử lý.",
}
statuses = Counter()
for case_id, (name, steps, expected) in sorted(cases.items()):
    case_no = int(case_id[-3:])
    item = results[case_id]
    raw_status = item.attrib["outcome"]
    error = (item.findtext(".//{*}ErrorInfo/{*}Message") or "").strip()
    status = {"Passed": "PASS", "Failed": "FAIL"}.get(raw_status, raw_status)
    assert status in {"PASS", "FAIL"}, raw_status
    statuses[status] += 1
    observed = pass_observed[case_no] if status == "PASS" else error
    if status == "FAIL" and case_no == 4 and "kích thước trang" in error:
        observed = "Giao diện hiện: Trang phải từ 1 và kích thước trang từ 1 đến 50. "
    if status == "FAIL" and case_no in {6, 7} and "kích thước trang" in error:
        observed = "Bị chặn ở bước tìm phòng bởi lỗi kích thước trang. Chưa tới bước bấm Đặt phòng."
    if status == "FAIL" and case_no == 12 and "thiếu Executive Suite" in error:
        observed = "Sơ đồ mẫu có Executive Suite 402 đang ở và thiếu phòng Executive Suite trống sạch. Chưa thực hiện được bước xác nhận đổi phòng."
    group = ("Đăng nhập và phân vai" if case_no <= 3 else "FR4 • API thật" if case_no <= 7
             else "FR4 • Demo" if case_no == 8 else "FR5 • Demo")
    hours, minutes, seconds = item.attrib["duration"].split(":")
    duration = round(int(hours) * 3600 + int(minutes) * 60 + float(seconds), 2)
    evidence = root / "evidence" / case_id
    photos = sorted(evidence.glob("*.png"))
    assert len(photos) >= 2, (case_id, len(photos))
    log = evidence / "steps.log"
    assert log.is_file(), case_id
    sheet.append([case_id, group, name, steps, expected, observed, status, duration,
                  "Mở ảnh", "Mở ảnh", "Mở log", error])
    row_no = sheet.max_row
    for col, file in ((9, photos[0]), (10, photos[-1]), (11, log)):
        cell = sheet.cell(row_no, col)
        cell.hyperlink = file.relative_to(root).as_posix()
        cell.style = "Hyperlink"
    sheet.row_dimensions[row_no].height = 94 if status == "FAIL" else 58
    tint, color = ("DCFCE7", "166534") if status == "PASS" else ("FEE2E2", "991B1B")
    marker = sheet.cell(row_no, 7)
    marker.fill = PatternFill("solid", fgColor=tint)
    marker.font = Font(bold=True, color=color)
    sheet.cell(row_no, 8).number_format = "0.00"

overview.append(["Kết quả kiểm thử frontend Aurora Hotel", ""])
overview.append(["Nhánh", "origin/feature/fe-be-integration"])
overview.append(["Commit", args.commit])
overview.append(["Bắt đầu (TRX)", trx.find("{*}Times").attrib["start"]])
overview.append(["Kết thúc (TRX)", trx.find("{*}Times").attrib["finish"]])
overview.append(["Môi trường", "Chrome + Selenium WebDriver + xUnit."])
overview.append(["Tổng số ca", len(cases)])
overview.append(["PASS", statuses["PASS"]])
overview.append(["FAIL", statuses["FAIL"]])
overview.append(["Phạm vi", "Các ca FR5 và nút Stripe demo dùng dữ liệu mô phỏng. Báo cáo ghi kết quả chạy tự động và ảnh, chưa có ký xác nhận quan sát thủ công."])
overview.append(["Cách đọc", "Các ca bị chặn ở một bước trước khi tới hành động chính vẫn có trạng thái FAIL của xUnit. Cột Kết quả ghi nhận nêu rõ điểm dừng."])
overview.append(["Bằng chứng", "Các liên kết ảnh và nhật ký trong Excel trỏ tới thư mục evidence kế bên workbook."])
overview.append(["Kết quả xUnit gốc", "selenium.trx"])
overview["B13"].hyperlink = "selenium.trx"
overview["B13"].style = "Hyperlink"
if any(results[f"TC-UI-FE-{number:03}"].attrib["outcome"] == "Failed" for number in (4, 6, 7)):
    overview.append(["Tìm và giữ phòng", "Xem kết quả ghi nhận của từng ca tìm và giữ phòng trong bảng chi tiết."])
if "thiếu Executive Suite" in (results["TC-UI-FE-012"].findtext(".//{*}ErrorInfo/{*}Message") or ""):
    overview.append(["Đổi phòng demo", "Booking đang lưu trú nằm ở Executive Suite 402. Dữ liệu demo không có Executive Suite trống sạch để thực hiện ca đổi phòng."])
overview.freeze_panes = "B2"

for target, widths in ((overview, [36, 107]), (sheet, [21, 23, 33, 47, 45, 57, 13, 19, 14, 14, 14, 63])):
    target.sheet_view.showGridLines = False
    for col_no, width in enumerate(widths, 1):
        target.column_dimensions[get_column_letter(col_no)].width = width
    for index, row in enumerate(target.iter_rows(), 1):
        for cell in row:
            cell.alignment = Alignment(vertical="center", wrap_text=True)
            if index == 1:
                cell.fill = PatternFill("solid", fgColor="17365D")
                cell.font = Font(color="FFFFFF", bold=True)
            elif index % 2 == 0 and cell.fill.patternType is None:
                cell.fill = PatternFill("solid", fgColor="EEF4FA")
    target.row_dimensions[1].height = 27
for index in range(2, overview.max_row + 1):
    overview.row_dimensions[index].height = 34 if index in {6, 10, 11, 12, 14, 15} else 22

target = root / "Ket-qua-Selenium-Frontend.xlsx"
workbook.save(target)
verified = load_workbook(target)
assert verified["14 ca Selenium"].max_row == 15
for row in verified["14 ca Selenium"].iter_rows(min_row=2):
    for cell in row[8:11]:
        assert (root / cell.hyperlink.target).is_file(), cell.hyperlink.target
assert statuses["PASS"] + statuses["FAIL"] == 14
counters = trx.find(".//{*}Counters").attrib
assert int(counters["total"]) == 14 and int(counters["passed"]) == statuses["PASS"] and int(counters["failed"]) == statuses["FAIL"]
print(target)
print(statuses)
