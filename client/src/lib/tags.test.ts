import { describe, expect, it } from 'vitest'
import type { ProjectTag } from '../api/types'
import { tagOptions } from './tags'

const tag = (name: string, paperCount: number): ProjectTag => ({ id: `id-${name}`, name, paperCount })

describe('tagOptions', () => {
  it('lists the tags that have papers, with their counts', () => {
    expect(tagOptions([tag('nlp', 2), tag('vision', 1)], '', true)).toEqual([
      { value: 'nlp', label: 'nlp (2)' },
      { value: 'vision', label: 'vision (1)' },
    ])
  })

  it('leaves out tags that no paper uses', () => {
    const values = tagOptions([tag('nlp', 2), tag('old-topic', 0)], '', true).map((o) => o.value)

    expect(values).toEqual(['nlp'])
  })

  it('keeps the selected tag when it has no papers or is not a tag of the project at all', () => {
    expect(tagOptions([tag('nlp', 2), tag('old-topic', 0)], 'old-topic', true)).toEqual([
      { value: 'nlp', label: 'nlp (2)' },
      { value: 'old-topic', label: 'old-topic (no papers)' },
    ])

    expect(tagOptions([tag('nlp', 2)], 'ghost', true).map((o) => o.label)).toEqual([
      'ghost (no papers)',
      'nlp (2)',
    ])
  })

  it('does not say the selected tag has no papers while the list is still loading', () => {
    expect(tagOptions([], 'nlp', false)).toEqual([{ value: 'nlp', label: 'nlp' }])
  })

  it('does not repeat the selected tag when it is already listed', () => {
    const values = tagOptions([tag('nlp', 2), tag('vision', 1)], 'nlp', true).map((o) => o.value)

    expect(values).toEqual(['nlp', 'vision'])
  })

  it('puts a selected tag that is not listed in its alphabetical place', () => {
    const values = tagOptions([tag('alpha', 1), tag('zeta', 1)], 'mid', true).map((o) => o.value)

    expect(values).toEqual(['alpha', 'mid', 'zeta'])
  })
})