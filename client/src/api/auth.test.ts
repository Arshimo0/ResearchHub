import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { tokenStore } from '../auth/tokenStore'
import { authApi } from './auth'

describe('authApi.logout', () => {
  const fetchMock = vi.fn()

  beforeEach(() => {
    fetchMock.mockReset()
    fetchMock.mockImplementation(async () => new Response(null, { status: 204 }))
    vi.stubGlobal('fetch', fetchMock)
    localStorage.clear()
    tokenStore.clear()
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('posts the refresh token to the logout endpoint, without a bearer token', async () => {
    tokenStore.setTokens('access-1', 'refresh-1')

    await authApi.logout('refresh-1')

    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(String(url)).toBe('http://api.test/api/auth/logout')
    expect(init.method).toBe('POST')
    expect(init.body).toBe(JSON.stringify({ refreshToken: 'refresh-1' }))
    expect((init.headers as Record<string, string>).Authorization).toBeUndefined()
  })
})