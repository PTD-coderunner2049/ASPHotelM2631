export function ensureValidDates(values) {
  if (values.end <= values.start) {
    throw new Error("Ngày trả phải sau ngày nhận.");
  }
}
