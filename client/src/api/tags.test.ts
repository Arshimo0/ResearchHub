import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ContractError } from './client'
import { paperKeys } from './papers'
import { tagKeys, tagsApi } from './tags'

describe('tagsApi', () => {
  const fetchMock = vi.fn()

  const respondWith = (body: unknown) =>
    fetchMock.mockImplementationOnce(
      async () =>
        new Response(JSON.stringify(body), { status: 200, headers: { 'Content-Type': 'application/json' } }),
    )

  beforeEach(() => {
    fetchMock.mockReset()
    fetchMock.mockImplementation(
      async () => new Response('[]', { status: 200, headers: { 'Content-Type': 'application/json' } }),
    )
    vi.stubGlobal('fetch', fetchMock)
  })

  afterEach(() => {
    vi.unstubAllGlobals()
    vi.restoreAllMocks()
  })

  it('lists the tags of a project', async () => {
    await tagsApi.listForProject('p1')

    expect(String(fetchMock.mock.calls[0][0])).toBe('http://api.test/api/projects/p1/tags')
  })

  it('encodes the project id', async () => {
    await tagsApi.listForProject('a/b')

    expect(String(fetchMock.mock.calls[0][0])).toBe('http://api.test/api/projects/a%2Fb/tags')
  })

  it('returns valid tags unchanged', async () => {
    const tags = [{ id: 't1', name: 'nlp', paperCount: 2 }]
    respondWith(tags)

    await expect(tagsApi.listForProject('p1')).resolves.toEqual(tags)
  })

  it('rejects a response that is not a list', async () => {
    respondWith({ message: 'nope' })

    const failure = tagsApi.listForProject('p1')

    await expect(failure).rejects.toBeInstanceOf(ContractError)
    await expect(failure).rejects.toThrow('did not send a list of tags')
  })

  it('rejects a tag whose count is not a number', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {})
    respondWith([{ id: 't1', name: 'nlp', paperCount: 'two' }])

    await expect(tagsApi.listForProject('p1')).rejects.toBeInstanceOf(ContractError)
  })

  it('caches a project’s tags under the papers key, so refreshing all papers refreshes them too', () => {
    expect(tagKeys.list('p1').slice(0, paperKeys.all.length)).toEqual(paperKeys.all)
  })
})