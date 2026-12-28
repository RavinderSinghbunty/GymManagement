import { useEffect, useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { getMember, updateMember, uploadMemberPhoto, type MemberDetails } from '@/api/members'
import { MemberForm } from '@/components/members/MemberForm'
import { describeFailure } from '@/lib/api-failure'

export function MemberEditPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const [member, setMember] = useState<MemberDetails | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!id) return
    getMember(id)
      .then(setMember)
      .catch((cause: unknown) => setError(cause instanceof Error ? cause.message : 'Member could not be loaded.'))
  }, [id])

  if (error) return <p className="text-sm text-destructive">{error}</p>
  if (!member || !id) return <p className="text-sm text-muted-foreground">Loading member...</p>

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold">Edit member</h2>
        <p className="text-sm text-muted-foreground">{member.memberCode}</p>
      </div>
      <MemberForm
        initial={member}
        submitLabel="Save changes"
        onSubmit={async (payload, photo) => {
          await updateMember(id, payload)
          if (photo) {
            await uploadMemberPhoto(id, photo).catch((cause: unknown) => {
              throw new Error(`The details were saved, but the photo was not. ${describeFailure(cause).message}`)
            })
          }
          navigate(`/admin/members/${id}`)
        }}
      />
    </div>
  )
}
