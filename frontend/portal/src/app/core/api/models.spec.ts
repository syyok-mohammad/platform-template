import { describe, expect, it } from 'vitest';
import { toPageQuery } from './models';

describe('toPageQuery', () => {
  it('turns a PrimeNG lazy event into page, pageSize and sort', () => {
    expect(toPageQuery({ first: 20, rows: 10, sortField: 'title', sortOrder: 1 })).toEqual({ page: 3, pageSize: 10, sort: 'title' });
  });

  it('marks descending sorts with a leading minus', () => {
    expect(toPageQuery({ first: 0, rows: 25, sortField: 'createdAt', sortOrder: -1 }).sort).toBe('-createdAt');
  });

  it('leaves sort out when the table is unsorted', () => {
    expect(toPageQuery({ first: 0, rows: 10 })).toEqual({ page: 1, pageSize: 10, sort: undefined });
  });
});
