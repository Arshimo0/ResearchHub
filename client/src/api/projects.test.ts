import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { projectsApi } from './projects'

describe('projectsApi management calls', () => {
  const fetchMock = vi.fn()

  beforeEach(() => {
    fetchMock.mockReset()
    fetchMock.mockImplementation(
      async () => new Response('{}', { status: 200, headers: { 'Content-Type': 'application/json' } }),
    )
    vi.stubGlobal('fetch', fetchMock)
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('changes a project status with PATCH', async () => {
    await projectsApi.changeStatus('p1', 'Archived')

    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(String(url)).toBe('http://api.test/api/projects/p1/status')
    expect(init.method).toBe('PATCH')
    expect(init.body).toBe(JSON.stringify({ status: 'Archived' }))
  })

  it('changes a member role with PATCH to the member address', async () => {
    await projectsApi.changeMemberRole('p1', 'u2', 'Owner')

    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(String(url)).toBe('http://api.test/api/projects/p1/members/u2')
    expect(init.method).toBe('PATCH')
    expect(init.body).toBe(JSON.stringify({ role: 'Owner' }))
  })

  it('encodes both ids', async () => {
    await projectsApi.changeMemberRole('a/b', 'c d', 'Member')

    expect(String(fetchMock.mock.calls[0][0])).toBe('http://api.test/api/projects/a%2Fb/members/c%20d')
  })
})