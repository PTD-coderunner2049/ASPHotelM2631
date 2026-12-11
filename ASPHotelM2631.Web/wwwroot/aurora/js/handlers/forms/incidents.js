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

  await dependencies.reload("Đã ghi nhận sự cố.");
  dependencies.go(4);
}
