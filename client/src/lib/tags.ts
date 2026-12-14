import type { ProjectTag } from '../api/types'

export interface TagOption {
  value: string
  label: string
}

/**
 * The choices for the tag filter: the tags that have papers, plus the tag that is currently selected,
 * so the control never claims "all tags" while a tag filter is active. A selected tag that is not
 * listed is shown as having no papers, once the list has loaded.
 */
export function tagOptions(tags: ProjectTag[], selected: string, loaded: boolean): TagOption[] {
  const options = tags
    .filter((tag) => tag.paperCount > 0)
    .map((tag) => ({ value: tag.name, label: `${tag.name} (${tag.paperCount})` }))

  if (selected && !options.some((option) => option.value === selected)) {
    options.push({ value: selected, label: loaded ? `${selected} (no papers)` : selected })
  }

  return options.sort((a, b) => (a.value < b.value ? -1 : a.value > b.value ? 1 : 0))
}