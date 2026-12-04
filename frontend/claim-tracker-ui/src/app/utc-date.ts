// The API stores every time in UTC, but SQLite loses the "this is UTC" marker, so dates arrive
// as "2026-12-04T08:39:20.178" with no trailing "Z". A browser reads a date like that as LOCAL
// time and shows it hours off. This adds the missing "Z" so the browser converts it correctly.
// Known gap: the cleaner fix is for the API to send the "Z" itself.
export function toUtcDate(value: string | null | undefined): Date | null {
  if (!value) {
    return null;
  }
  const hasZone = /(Z|[+-]\d{2}:\d{2})$/i.test(value);
  return new Date(hasZone ? value : value + 'Z');
}
