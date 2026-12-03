import { apiClient } from './apiClient';
import type {
  CreateSessionRequest,
  PagedResult,
  SaveAttendanceRequest,
  SessionAttendanceResponse,
  SessionFilterParams,
  SessionResponse,
  UpdateSessionRequest,
} from '../types/session';

export type CenterClosure = { startDate: string; resumeDate: string };

export const sessionApi = {
  getClosures: (fromDate: string, toDate: string) =>
    apiClient<CenterClosure[]>('/api/sessions/closures', { params: { fromDate, toDate } }),

  createClosure: (startDate: string, duration: string) =>
    apiClient<CenterClosure>('/api/sessions/closures', {
      method: 'POST', body: JSON.stringify({ startDate, duration }),
    }),

  getSessions: (params?: SessionFilterParams) =>
    apiClient<PagedResult<SessionResponse>>('/api/sessions', {
      params: params as Record<string, unknown>,
    }),

  synchronizeWeek: (fromDate: string, toDate: string, filters: { classId?: number; teacherId?: string }) =>
    apiClient<void>('/api/sessions/weekly-sync', { method: 'POST', params: { fromDate, toDate, ...filters } }),

  getSessionById: (id: number) =>
    apiClient<SessionResponse>(`/api/sessions/${id}`),

  createSession: (body: CreateSessionRequest) =>
    apiClient<SessionResponse>('/api/sessions', {
      method: 'POST',
      body: JSON.stringify(body),
    }),

  updateSession: (id: number, body: UpdateSessionRequest) =>
    apiClient<SessionResponse>(`/api/sessions/${id}`, {
      method: 'PUT',
      body: JSON.stringify(body),
    }),

  cancelSession: (id: number) =>
    apiClient<void>(`/api/sessions/${id}/cancel`, { method: 'POST' }),

  completeSession: (id: number) =>
    apiClient<void>(`/api/sessions/${id}/complete`, { method: 'POST' }),

  getAttendance: (sessionId: number) =>
    apiClient<SessionAttendanceResponse>(`/api/sessions/${sessionId}/attendance`),

  saveAttendance: (sessionId: number, body: SaveAttendanceRequest) =>
    apiClient<void>(`/api/sessions/${sessionId}/attendance`, {
      method: 'PUT',
      body: JSON.stringify(body),
    }),
};
