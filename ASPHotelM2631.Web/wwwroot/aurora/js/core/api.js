const sessionKey = "aurora-session-v1";

export function getSession() {
  try {
    const value = JSON.parse(sessionStorage.getItem(sessionKey));
    if (value?.token && new Date(value.expiresAt) > new Date()) return value;
  } catch {
    // Treat invalid session data as signed out.
  }
  sessionStorage.removeItem(sessionKey);
  return null;
}

export function setSession(value) {
  sessionStorage.setItem(sessionKey, JSON.stringify(value));
}

export function clearSession() {
  sessionStorage.removeItem(sessionKey);
}

export function recordClick(actionName) {
  const session = getSession();
  if (!session) return;
  void fetch("/api/activity-logs", {
    method: "POST",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${session.token}` },
    body: JSON.stringify({
      activityType: "Click",
      actionName: `click ${actionName}`,
      httpMethod: "UI",
      requestPath: window.location.pathname,
      statusCode: 200,
    }),
  });
}

export function query(values) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) {
    if (value !== undefined && value !== null && value !== "")
      params.set(key, value);
  }
  return params.size ? `?${params}` : "";
}

export async function api(path, { method = "GET", body, auth = false } = {}) {
  const headers = { Accept: "application/json" };
  if (body !== undefined) headers["Content-Type"] = "application/json";
  if (auth) {
    const session = getSession();
    if (!session) throw new Error("Vui lòng đăng nhập để tiếp tục.");
    headers.Authorization = `Bearer ${session.token}`;
  }

  let response;
  try {
    response = await fetch(path, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    throw new Error(
      "Không kết nối được máy chủ. Hãy kiểm tra ứng dụng đang chạy.",
    );
  }

  if (response.status === 204) return null;
  const data = (response.headers.get("content-type") || "").includes("json")
    ? await response.json()
    : await response.text();
  if (response.ok) return data;

  if (response.status === 401 && auth) clearSession();
  const validation =
    data?.errors && Object.values(data.errors).flat().join(" ");
  throw new Error(
    validation ||
      data?.message ||
      data?.detail ||
      data?.title ||
      `Yêu cầu thất bại (${response.status}).`,
  );
}
