import { ContractError, request } from './client'
import { paperKeys } from './papers'
import type { ProjectTag } from './types'

export const tagKeys = {
  // A project's tags are created, counted and orphaned by paper changes, so they live under the
  // papers key: every "refresh all papers" call refreshes them too.
  list: (projectId: string) => [...paperKeys.all, 'tags', projectId] as const,
}

function checkTag(tag: ProjectTag): ProjectTag {
  if (tag && typeof tag.id === 'string' && typeof tag.name === 'string' && typeof tag.paperCount === 'number') {
    return tag
  }

  console.error('Unexpected tag data from the server:', tag)
  throw new ContractError('The server sent a tag this app does not understand.')
}

export const tagsApi = {
  listForProject: async (projectId: string) => {
    const tags = await request<ProjectTag[]>(`/api/projects/${encodeURIComponent(projectId)}/tags`)

    if (!Array.isArray(tags)) throw new ContractError('The server did not send a list of tags.')

    return tags.map(checkTag)
  },
}