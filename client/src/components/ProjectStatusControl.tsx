
import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { errorMessage } from '../api/client'
import { projectsApi } from '../api/projects'
import type { Project, ProjectStatus } from '../api/types'
import { useApplyProject } from '../api/useApplyProject'

const STATUSES: ProjectStatus[] = ['Active', 'Completed', 'Archived']

export function ProjectStatusControl({ project }: { project: Project }) {
  const applyProject = useApplyProject()
  const [error, setError] = useState<string | null>(null)
  const [selectedStatus, setSelectedStatus] = useState<ProjectStatus>(project.status)

  const change = useMutation({
    mutationFn: (status: ProjectStatus) =>
      projectsApi.changeStatus(project.id, status),
    onSuccess: (updatedProject) => {
      applyProject(updatedProject)
      setSelectedStatus(updatedProject.status)
    },
  })

  async function handleChange(status: ProjectStatus) {
    setError(null)
    setSelectedStatus(status)

    try {
      await change.mutateAsync(status)
    } catch (e) {
      setError(errorMessage(e))
      setSelectedStatus(project.status)
    }
  }

  return (
    <div>
      <select
        aria-label="Project status"
        value={selectedStatus}
        disabled={change.isPending}
        onChange={(e) => void handleChange(e.target.value as ProjectStatus)}
        className="rounded-control border border-line bg-surface-raised px-2 py-1.5 text-sm text-ink focus:ring-2 focus:ring-accent focus:outline-none disabled:cursor-not-allowed disabled:opacity-60"
      >
        {STATUSES.map((status) => (
          <option key={status} value={status}>
            {status}
          </option>
        ))}
      </select>

      {error && (
        <p role="alert" className="mt-1 text-xs text-danger">
          {error}
        </p>
      )}
    </div>
  )
}
