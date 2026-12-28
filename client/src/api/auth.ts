import { request } from './client'

export const authApi = {
  /** Asks the server to revoke a refresh token. No access token is sent, since the refresh token is the proof. */
  logout: (refreshToken: string) =>
    request<void>('/api/auth/logout', { method: 'POST', body: { refreshToken }, auth: false }),
}