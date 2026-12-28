import { useState } from 'react'
import { useNavigate } from 'react-router'
import { createMember, uploadMemberPhoto } from '@/api/members'
import { MemberForm } from '@/components/members/MemberForm'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { ErrorState } from '@/components/ui/feedback'
import { describeFailure } from '@/lib/api-failure'

export function MemberCreatePage() {
  const navigate = useNavigate()
  const [issuedPin, setIssuedPin] = useState<string | null>(null)
  const [createdId, setCreatedId] = useState<string | null>(null)
  const [photoError, setPhotoError] = useState<string | null>(null)

  if (issuedPin && createdId) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>Member created</CardTitle>
          <CardDescription>Share this initial PIN with the member. They will activate with their registered mobile number. The PIN will not be shown again.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <p className="text-2xl font-semibold tracking-widest">{issuedPin}</p>
          {photoError && <ErrorState message={`The member was created, but the photo was not saved. ${photoError} You can add it from Edit.`} />}
          <Button type="button" className="w-full sm:w-auto" onClick={() => navigate(`/admin/members/${createdId}`)}>
            Open member profile
          </Button>
        </CardContent>
      </Card>
    )
  }

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-2xl font-semibold">Add member</h2>
        <p className="text-sm text-muted-foreground">A unique member code and initial PIN will be generated automatically. Members activate with their mobile number and PIN.</p>
      </div>
      <MemberForm
        submitLabel="Create member"
        onSubmit={async (payload, photo) => {
          const created = await createMember(payload)
          if (photo) {
            // The member already exists, so a photo problem must not hide the PIN.
            await uploadMemberPhoto(created.member.id, photo).catch((cause: unknown) => setPhotoError(describeFailure(cause).message))
          }
          setCreatedId(created.member.id)
          setIssuedPin(created.initialPin)
        }}
      />
    </div>
  )
}
