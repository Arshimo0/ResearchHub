import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { errorMessage } from '../api/client'
import { projectsApi } from '../api/projects'
import { taskKeys } from '../api/tasks'
import type { Project, ProjectRole } from '../api/types'
import { useApplyProject } from '../api/useApplyProject'
import { formatDate } from '../lib/format'
import { AddMemberForm } from './AddMemberForm'
import { Badge } from './Badge'
import { Button } from './Button'
import { FormError } from './FormError'
import { StepDownDialog } from './StepDownDialog'

interface MembersSectionProps {
  project: Project
  currentUserId?: string
  isOwner: boolean
}

export function MembersSection({ project, currentUserId, isOwner }: MembersSectionProps) {
  const applyProject = useApplyProject()
  const queryClient = useQueryClient()
  const [actionError, setActionError] = useState<string | null>(null)
  const [steppingDown, setSteppingDown] = useState(false)
  const [stepDownError, setStepDownError] = useState<string | null>(null)

  const removeMember = useMutation({
    mutationFn: (userId: string) => projectsApi.removeMember(project.id, userId),
    onSuccess: (updated) => {
      applyProject(updated)
      // The server unassigns the removed member's unfinished tasks, so cached task lists are stale.
      void queryClient.invalidateQueries({ queryKey: taskKeys.all })
    },
  })

  const changeRole = useMutation({
    mutationFn: ({ userId, role }: { userId: string; role: ProjectRole }) =>
      projectsApi.changeMemberRole(project.id, userId, role),
    onSuccess: applyProject,
  })

  // One member action at a time, so two changes cannot race each other.
  const busy = removeMember.isPending || changeRole.isPending
  const ownerCount = project.members.filter((m) => m.role === 'Owner').length

  async function handleRemove(userId: string) {
    setActionError(null)

    try {
      await removeMember.mutateAsync(userId)
    } catch (error) {
      setActionError(errorMessage(error))
    }
  }

  async function handleRoleChange(userId: string, role: ProjectRole) {
    setActionError(null)

    try {
      await changeRole.mutateAsync({ userId, role })
    } catch (error) {
      setActionError(errorMessage(error))
    }
  }

  async function handleStepDown() {
    if (!currentUserId) return
    setStepDownError(null)

    try {
      await changeRole.mutateAsync({ userId: currentUserId, role: 'Member' })
      setSteppingDown(false)
    } catch (error) {
      setStepDownError(errorMessage(error))
    }
  }

  function closeStepDown() {
    setSteppingDown(false)
    setStepDownError(null)
  }

  return (
    <section className="rounded-card border border-line bg-surface p-6 backdrop-blur-md">
      <h2 className="text-lg font-semibold tracking-tight">Members ({project.members.length})</h2>

      {isOwner ? <AddMemberForm projectId={project.id} /> : null}

      <div className="mt-4">
        <FormError message={actionError} />
      </div>

      <ul aria-label="Members" className="mt-2 divide-y divide-line">
        {project.members.map((member) => {
          const isSelf = member.userId === currentUserId

          return (
            <li key={member.userId} className="flex items-center justify-between gap-4 py-3">
              <div className="flex items-center gap-3">
                <span
                  aria-hidden="true"
                  className="flex size-9 items-center justify-center rounded-full bg-accent/15 text-sm font-semibold text-accent"
                >
                  {member.displayName.trim().charAt(0).toUpperCase() || '?'}
                </span>
                <div>
                  <p className="font-medium">
                    {member.displayName}
                    {isSelf ? <span className="ml-2 text-xs font-normal text-ink-faint">(you)</span> : null}
                  </p>
                  <p className="text-xs text-ink-faint">Joined {formatDate(member.joinedAt)}</p>
                </div>
              </div>

              <div className="flex flex-wrap items-center justify-end gap-3">
                <Badge tone={member.role === 'Owner' ? 'accent' : 'neutral'}>{member.role}</Badge>

                {/* The API decides what is allowed. These only avoid offering what it would refuse. */}
                {isOwner && member.role === 'Member' ? (
                  <Button
                    variant="ghost"
                    size="sm"
                    aria-label={`Make ${member.displayName} an owner`}
                    disabled={busy}
                    onClick={() => void handleRoleChange(member.userId, 'Owner')}
                  >
                    Make owner
                  </Button>
                ) : null}

                {isOwner && member.role === 'Owner' && !isSelf ? (
                  <Button
                    variant="ghost"
                    size="sm"
                    aria-label={`Make ${member.displayName} a member`}
                    disabled={busy}
                    onClick={() => void handleRoleChange(member.userId, 'Member')}
                  >
                    Make member
                  </Button>
                ) : null}

                {/* The only owner cannot step down, so no button is offered. */}
                {isOwner && member.role === 'Owner' && isSelf && ownerCount > 1 ? (
                  <Button
                    variant="ghost"
                    size="sm"
                    aria-label="Step down as owner"
                    disabled={busy}
                    onClick={() => setSteppingDown(true)}
                  >
                    Step down
                  </Button>
                ) : null}

                {/* No remove button on your own row: leaving a project is a different feature. */}
                {isOwner && !isSelf ? (
                  <Button
                    variant="dangerGhost"
                    size="sm"
                    aria-label={`Remove ${member.displayName}`}
                    disabled={busy}
                    onClick={() => void handleRemove(member.userId)}
                  >
                    Remove
                  </Button>
                ) : null}
              </div>
            </li>
          )
        })}
      </ul>

      {isOwner && ownerCount === 1 && project.members.length > 1 ? (
        <p className="mt-3 text-xs text-ink-faint">
          You are the only owner, so you can't step down. Make another member an owner first.
        </p>
      ) : null}

      <StepDownDialog
        open={steppingDown}
        busy={changeRole.isPending}
        error={stepDownError}
        onConfirm={() => void handleStepDown()}
        onClose={closeStepDown}
      />
    </section>
  )
}