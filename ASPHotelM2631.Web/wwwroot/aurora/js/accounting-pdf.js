const pageSize = [595.28, 841.89];
const margin = 48;
const textWidth = pageSize[0] - margin * 2;

const amount = (value) => `${Number(value || 0).toLocaleString("vi-VN")} VND`;

export async function downloadInvoicePdf(bill) {
  if (!bill?.invoiceId) throw new Error("Cần lập hóa đơn trước khi tải PDF.");
  if (!window.PDFLib || !window.fontkit)
    throw new Error("Không tải được thư viện tạo PDF.");

  const fontResponse = await fetch(new URL("../fonts/NotoSans.ttf", import.meta.url));
  if (!fontResponse.ok) throw new Error("Không tải được phông chữ cho hóa đơn.");

  const { PDFDocument, rgb } = window.PDFLib;
  const pdf = await PDFDocument.create();
  pdf.registerFontkit(window.fontkit);
  // fontkit có thể làm mất glyph tiếng Việt khi subset; nhúng font đầy đủ để
  // chữ và dấu trong PDF giữ đúng vị trí. File tăng tối đa khoảng 2 MB.
  const font = await pdf.embedFont(await fontResponse.arrayBuffer(), { subset: false });
  pdf.setTitle(`Hóa đơn ${bill.code}`);
  pdf.setAuthor("Aurora Hotel");

  let page = pdf.addPage(pageSize);
  let y = pageSize[1] - margin;
  const navy = rgb(0.07, 0.14, 0.26);
  const gray = rgb(0.35, 0.4, 0.48);

  function ensureSpace(height) {
    if (y - height >= margin + 20) return;
    page = pdf.addPage(pageSize);
    y = pageSize[1] - margin;
  }

  function linesFor(text, size) {
    const words = String(text ?? "").split(/\s+/);
    const lines = [];
    let current = "";
    for (const word of words) {
      const candidate = current ? `${current} ${word}` : word;
      if (current && font.widthOfTextAtSize(candidate, size) > textWidth) {
        lines.push(current);
        current = word;
      } else {
        current = candidate;
      }
    }
    if (current) lines.push(current);
    return lines;
  }

  function write(text, size = 10, color = navy, gap = 5) {
    for (const line of linesFor(text, size)) {
      ensureSpace(size + gap);
      page.drawText(line, { x: margin, y, size, font, color });
      y -= size + gap;
    }
  }

  function heading(text) {
    y -= 10;
    ensureSpace(38);
    write(text, 13);
    page.drawLine({
      start: { x: margin, y: y + 2 },
      end: { x: pageSize[0] - margin, y: y + 2 },
      thickness: 0.7,
      color: gray,
    });
    y -= 10;
  }

  write("AURORA HOTEL", 17);
  write(`HÓA ĐƠN #${bill.invoiceId}`, 20);
  y -= 12;
  write(`Mã booking: ${bill.code}`);
  write(`Khách hàng: ${bill.guest}`);
  write(`Ngày lập: ${bill.issuedAt
    ? new Date(bill.issuedAt).toLocaleString("vi-VN")
    : "—"}`);

  heading("CHI TIẾT TIỀN PHÒNG VÀ DỊCH VỤ");
  write(`Tiền phòng: ${amount(bill.roomAmount)}`);
  for (const item of bill.services.filter((service) => !service.isVoided)) {
    write(`${item.name} · ${item.quantity} × ${amount(item.unitPrice)} = ${amount(item.quantity * item.unitPrice)}`);
  }
  write(`Tiền dịch vụ: ${amount(bill.serviceAmount)}`);

  heading("TỔNG THANH TOÁN");
  write(`Tổng hóa đơn: ${amount(bill.totalAmount)}`, 12);
  write(`Đã thu: ${amount(bill.paidAmount)}`);
  write(`Còn phải thu: ${amount(bill.balance)}`);
  write(`Trạng thái: ${bill.invoiceStatus === "Paid" ? "Đã thanh toán" : "Chưa thanh toán"}`);

  heading("GIAO DỊCH ĐÃ GHI NHẬN");
  const payments = bill.payments.filter((payment) => payment.status === "Succeeded");
  if (!payments.length) write("Chưa có giao dịch.");
  for (const payment of payments) {
    write(`${payment.method} · ${payment.txnRef} · ${amount(payment.type === "Refund" ? -payment.amount : payment.amount)}`, 9);
  }

  pdf.getPages().forEach((item, index) => {
    item.drawText(`Aurora Hotel · Trang ${index + 1}/${pdf.getPageCount()}`, {
      x: margin,
      y: 27,
      size: 8,
      font,
      color: gray,
    });
  });

  const bytes = await pdf.save();
  const url = URL.createObjectURL(new Blob([bytes], { type: "application/pdf" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = `Hoa-don-${String(bill.code).replace(/[^A-Za-z0-9_-]/g, "")}.pdf`;
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
