import { api } from "../../core/api.js";

export async function reportIncident(values, dependencies) {
  await api(`/api/staff/rooms/${values.roomId}/incidents`, {
    method: "POST",
    auth: true,
    body: {
      description: values.description,
      blocksRoom: values.blocksRoom === "true",
    },
  });

  delete dependencies.ctx.issueRoomId;
  await dependencies.reload("Đã gửi báo cáo sự cố cho lễ tân và quản trị.");
}
