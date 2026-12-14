import { api } from "../../core/api.js";

export async function reportIncident(values, dependencies) {
  const description = values.category === "Khác" ? values.description : null;
  if (!values.category || (values.category === "Khác" && !description?.trim()))
    throw new Error("Hãy chọn loại sự cố hoặc nhập mô tả cho mục Khác.");
  const report = await api(`/api/staff/rooms/${values.roomId}/incidents`, {
    method: "POST",
    auth: true,
    body: {
      category: values.category,
      description,
      blocksRoom: values.blocksRoom === "true",
    },
  });

  // Giữ modal mở; sau khi reload sẽ hiển thị lại chính phiếu vừa lưu trong DB.
  dependencies.ctx.lastReportedIncidentId = String(report.id);
  await dependencies.reload("Đã lưu phiếu và gửi tới lễ tân, quản lý.");
}
