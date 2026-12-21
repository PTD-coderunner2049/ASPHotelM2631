import { api } from "../../core/api.js";

export function selectIncidentRoom(values, dependencies) {
  delete dependencies.ctx.issueChooser;
  dependencies.ctx.issueRoomId = values.roomId;
  dependencies.render();
}

export async function updateIncident(values, dependencies) {
  await api(`/api/staff/incidents/${encodeURIComponent(dependencies.ctx.issueEditId)}`, {
    method: "PATCH",
    auth: true,
    body: {
      description: values.description,
      blocksRoom: values.blocksRoom === "true",
    },
  });
  delete dependencies.ctx.issueRoomId;
  delete dependencies.ctx.issueEditId;
  await dependencies.reload("Đã cập nhật sự cố.");
}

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
  delete dependencies.ctx.issueChooser;
  await dependencies.reload("Đã gửi báo cáo sự cố cho lễ tân và quản trị.");
}
