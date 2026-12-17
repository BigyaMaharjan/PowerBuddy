// YYYY-MM-DD in local time: the format the API's DateOnly expects.
export function localDate(date: Date): string {
  const offset = date.getTimezoneOffset() * 60000;
  return new Date(date.getTime() - offset).toISOString().slice(0, 10);
}
