import { Injectable, inject } from '@angular/core';
import { Api } from '../../core/api/api';
import { PageQuery, PagedResult, RequestCategory, RequestPriority, RequestStats, RequestStatus, ServiceRequest, ServiceRequestInput } from '../../core/api/models';

export const CATEGORIES: RequestCategory[] = ['Access', 'Hardware', 'Software', 'Data', 'Other'];
export const PRIORITIES: RequestPriority[] = ['Low', 'Medium', 'High', 'Critical'];
export const STATUSES: RequestStatus[] = ['Draft', 'Submitted', 'InProgress', 'Completed', 'Rejected'];
export const CHANNELS = ['portal', 'email', 'phone', 'walkIn'];
export const TAGS = ['urgent', 'vip', 'it', 'finance', 'hr', 'security', 'audit'];

export function statusSeverity(status: RequestStatus): 'success' | 'info' | 'warn' | 'danger' | 'secondary' {
  switch (status) {
    case 'Completed': return 'success';
    case 'InProgress': return 'info';
    case 'Submitted': return 'warn';
    case 'Rejected': return 'danger';
    default: return 'secondary';
  }
}

export function prioritySeverity(priority: RequestPriority): 'success' | 'info' | 'warn' | 'danger' | 'secondary' {
  switch (priority) {
    case 'Critical': return 'danger';
    case 'High': return 'warn';
    case 'Medium': return 'info';
    default: return 'secondary';
  }
}

/** /api/v1/sample/requests. */
@Injectable({ providedIn: 'root' })
export class SampleApi {
  private readonly api = inject(Api);

  list = (query: PageQuery & { search?: string; status?: RequestStatus | null }) =>
    this.api.get<PagedResult<ServiceRequest>>('/sample/requests', { ...query });
  get = (id: string) => this.api.get<ServiceRequest>(`/sample/requests/${id}`);
  stats = () => this.api.get<RequestStats>('/sample/requests/stats');
  create = (input: ServiceRequestInput) => this.api.post<ServiceRequest>('/sample/requests', input);
  update = (id: string, input: ServiceRequestInput) => this.api.put<ServiceRequest>(`/sample/requests/${id}`, input);
  remove = (id: string) => this.api.delete(`/sample/requests/${id}`);
}
