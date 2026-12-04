import { toUtcDate } from './utc-date';

describe('toUtcDate', () => {
  it('treats a date with no zone as UTC (the SQLite case)', () => {
    expect(toUtcDate('2026-12-04T08:39:20.178')?.toISOString()).toBe('2026-12-04T08:39:20.178Z');
  });

  it('leaves a date that already has Z unchanged', () => {
    expect(toUtcDate('2026-12-04T08:39:20Z')?.toISOString()).toBe('2026-12-04T08:39:20.000Z');
  });

  it('respects an explicit offset', () => {
    expect(toUtcDate('2026-12-04T10:00:00+02:00')?.toISOString()).toBe('2026-12-04T08:00:00.000Z');
  });

  it('returns null for empty values', () => {
    expect(toUtcDate(null)).toBeNull();
    expect(toUtcDate(undefined)).toBeNull();
    expect(toUtcDate('')).toBeNull();
  });
});
