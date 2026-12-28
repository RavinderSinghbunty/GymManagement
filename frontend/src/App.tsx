import { lazy, Suspense } from 'react'
import { Navigate, Route, Routes } from 'react-router'
import { RequireAdmin } from '@/auth/RequireAdmin'
import { RequireMemberDevice } from '@/auth/RequireMemberDevice'
import { AdminLayout } from '@/layouts/AdminLayout'
import { MemberLayout } from '@/layouts/MemberLayout'
import { LoadingState } from '@/components/ui/feedback'
import { AdminLoginPage } from '@/pages/admin/AdminLoginPage'
import { MemberAttendancePage } from '@/pages/member/MemberAttendancePage'
import { HomePage } from '@/pages/HomePage'

const MemberCreatePage = lazy(() => import('@/pages/admin/MemberCreatePage').then((module) => ({ default: module.MemberCreatePage })))
const MemberEditPage = lazy(() => import('@/pages/admin/MemberEditPage').then((module) => ({ default: module.MemberEditPage })))
const MemberListPage = lazy(() => import('@/pages/admin/MemberListPage').then((module) => ({ default: module.MemberListPage })))
const MemberProfilePage = lazy(() => import('@/pages/admin/MemberProfilePage').then((module) => ({ default: module.MemberProfilePage })))
const AssignMembershipPage = lazy(() => import('@/pages/admin/AssignMembershipPage').then((module) => ({ default: module.AssignMembershipPage })))
const DashboardPage = lazy(() => import('@/pages/admin/DashboardPage').then((module) => ({ default: module.DashboardPage })))
const PlanCreatePage = lazy(() => import('@/pages/admin/PlanCreatePage').then((module) => ({ default: module.PlanCreatePage })))
const PlanEditPage = lazy(() => import('@/pages/admin/PlanEditPage').then((module) => ({ default: module.PlanEditPage })))
const PlanListPage = lazy(() => import('@/pages/admin/PlanListPage').then((module) => ({ default: module.PlanListPage })))
const RenewMembershipPage = lazy(() => import('@/pages/admin/RenewMembershipPage').then((module) => ({ default: module.RenewMembershipPage })))
const SubscriptionDetailsPage = lazy(() => import('@/pages/admin/SubscriptionDetailsPage').then((module) => ({ default: module.SubscriptionDetailsPage })))
const PaymentDetailsPage = lazy(() => import('@/pages/admin/PaymentDetailsPage').then((module) => ({ default: module.PaymentDetailsPage })))
const PaymentListPage = lazy(() => import('@/pages/admin/PaymentListPage').then((module) => ({ default: module.PaymentListPage })))
const PaymentReceiptPage = lazy(() => import('@/pages/admin/PaymentReceiptPage').then((module) => ({ default: module.PaymentReceiptPage })))
const RecordPaymentPage = lazy(() => import('@/pages/admin/RecordPaymentPage').then((module) => ({ default: module.RecordPaymentPage })))
const RefundPaymentPage = lazy(() => import('@/pages/admin/RefundPaymentPage').then((module) => ({ default: module.RefundPaymentPage })))
const ReportsPage = lazy(() => import('@/pages/admin/ReportsPage').then((module) => ({ default: module.ReportsPage })))
const AttendancePage = lazy(() => import('@/pages/admin/AttendancePage').then((module) => ({ default: module.AttendancePage })))
const AttendanceQrPage = lazy(() => import('@/pages/admin/AttendanceQrPage').then((module) => ({ default: module.AttendanceQrPage })))
const KioskManagementPage = lazy(() => import('@/pages/admin/KioskManagementPage').then((module) => ({ default: module.KioskManagementPage })))
const EngagementPage = lazy(() => import('@/pages/admin/EngagementPage').then((module) => ({ default: module.EngagementPage })))
const ExerciseLibraryPage = lazy(() => import('@/pages/admin/ExerciseLibraryPage').then((module) => ({ default: module.ExerciseLibraryPage })))
const ExerciseFormPage = lazy(() => import('@/pages/admin/ExerciseFormPage').then((module) => ({ default: module.ExerciseFormPage })))
const WorkoutPlanListPage = lazy(() => import('@/pages/admin/WorkoutPlanListPage').then((module) => ({ default: module.WorkoutPlanListPage })))
const WorkoutPlanBuilderPage = lazy(() => import('@/pages/admin/WorkoutPlanBuilderPage').then((module) => ({ default: module.WorkoutPlanBuilderPage })))
const WorkoutPlanPreviewPage = lazy(() => import('@/pages/admin/WorkoutPlanPreviewPage').then((module) => ({ default: module.WorkoutPlanPreviewPage })))
const WorkoutAssignmentPage = lazy(() => import('@/pages/admin/WorkoutAssignmentPage').then((module) => ({ default: module.WorkoutAssignmentPage })))
const WorkoutConsistencyPage = lazy(() => import('@/pages/admin/WorkoutConsistencyPage').then((module) => ({ default: module.WorkoutConsistencyPage })))
const MemberAchievementsPage = lazy(() => import('@/pages/member/MemberAchievementsPage').then((module) => ({ default: module.MemberAchievementsPage })))
const MemberProgressPage = lazy(() => import('@/pages/member/MemberProgressPage').then((module) => ({ default: module.MemberProgressPage })))
const MemberExercisePerformancePage = lazy(() => import('@/pages/member/MemberExercisePerformancePage').then((module) => ({ default: module.MemberExercisePerformancePage })))
const MemberExercisePerformanceDetailPage = lazy(() => import('@/pages/member/MemberExercisePerformanceDetailPage').then((module) => ({ default: module.MemberExercisePerformanceDetailPage })))
const MemberQrPage = lazy(() => import('@/pages/member/MemberQrPage').then((module) => ({ default: module.MemberQrPage })))
const MemberAttendanceHistoryPage = lazy(() => import('@/pages/member/MemberAttendanceHistoryPage').then((module) => ({ default: module.MemberAttendanceHistoryPage })))
const MemberDashboardPage = lazy(() => import('@/pages/member/MemberDashboardPage').then((module) => ({ default: module.MemberDashboardPage })))
const MemberDevicesPage = lazy(() => import('@/pages/member/MemberDevicesPage').then((module) => ({ default: module.MemberDevicesPage })))
const MemberMembershipPage = lazy(() => import('@/pages/member/MemberMembershipPage').then((module) => ({ default: module.MemberMembershipPage })))
const MemberPaymentsPage = lazy(() => import('@/pages/member/MemberPaymentsPage').then((module) => ({ default: module.MemberPaymentsPage })))
const MemberReceiptPage = lazy(() => import('@/pages/member/MemberReceiptPage').then((module) => ({ default: module.MemberReceiptPage })))
const MemberSelfProfilePage = lazy(() => import('@/pages/member/MemberSelfProfilePage').then((module) => ({ default: module.MemberSelfProfilePage })))
const MemberWorkoutPage = lazy(() => import('@/pages/member/MemberWorkoutPage').then((module) => ({ default: module.MemberWorkoutPage })))
const MemberWorkoutSessionPage = lazy(() => import('@/pages/member/MemberWorkoutSessionPage').then((module) => ({ default: module.MemberWorkoutSessionPage })))
const MemberWorkoutHistoryPage = lazy(() => import('@/pages/member/MemberWorkoutHistoryPage').then((module) => ({ default: module.MemberWorkoutHistoryPage })))
const MemberWorkoutHistoryDetailPage = lazy(() => import('@/pages/member/MemberWorkoutHistoryDetailPage').then((module) => ({ default: module.MemberWorkoutHistoryDetailPage })))
const KioskAttendancePage = lazy(() => import('@/pages/kiosk/KioskAttendancePage').then((module) => ({ default: module.KioskAttendancePage })))

export default function App() {
  return (
    <Suspense fallback={<div className="p-6"><LoadingState message="Loading..." /></div>}>
      <Routes>
        <Route path="/" element={<HomePage />} />
        <Route path="/admin/login" element={<AdminLoginPage />} />
        <Route path="/kiosk/attendance" element={<KioskAttendancePage />} />
        <Route path="/member" element={<MemberLayout />}>
          <Route index element={<Navigate to="/member/dashboard" replace />} />
          <Route path="attendance" element={<MemberAttendancePage />} />
          <Route element={<RequireMemberDevice />}>
            <Route path="dashboard" element={<MemberDashboardPage />} />
            <Route path="profile" element={<MemberSelfProfilePage />} />
            <Route path="qr" element={<MemberQrPage />} />
            <Route path="membership" element={<MemberMembershipPage />} />
            <Route path="payments" element={<MemberPaymentsPage />} />
            <Route path="payments/:id/receipt" element={<MemberReceiptPage />} />
            <Route path="attendance/history" element={<MemberAttendanceHistoryPage />} />
            <Route path="achievements" element={<MemberAchievementsPage />} />
            <Route path="progress" element={<MemberProgressPage />} />
            <Route path="progress/exercises" element={<MemberExercisePerformancePage />} />
            <Route path="progress/exercises/:exerciseId" element={<MemberExercisePerformanceDetailPage />} />
            <Route path="devices" element={<MemberDevicesPage />} />
            <Route path="workout" element={<MemberWorkoutPage />} />
            <Route path="workout/session/:sessionId" element={<MemberWorkoutSessionPage />} />
            <Route path="workout/history" element={<MemberWorkoutHistoryPage />} />
            <Route path="workout/history/:sessionId" element={<MemberWorkoutHistoryDetailPage />} />
          </Route>
        </Route>
        <Route element={<RequireAdmin />}>
          <Route path="/admin" element={<AdminLayout />}>
            <Route index element={<DashboardPage />} />
            <Route path="members" element={<MemberListPage />} />
            <Route path="members/new" element={<MemberCreatePage />} />
            <Route path="members/:id" element={<MemberProfilePage />} />
            <Route path="members/:id/edit" element={<MemberEditPage />} />
            <Route path="members/:id/subscriptions/new" element={<AssignMembershipPage />} />
            <Route path="plans" element={<PlanListPage />} />
            <Route path="plans/new" element={<PlanCreatePage />} />
            <Route path="plans/:id/edit" element={<PlanEditPage />} />
            <Route path="subscriptions/:id" element={<SubscriptionDetailsPage />} />
            <Route path="subscriptions/:id/renew" element={<RenewMembershipPage />} />
            <Route path="payments" element={<PaymentListPage />} />
            <Route path="payments/new" element={<RecordPaymentPage />} />
            <Route path="payments/:id" element={<PaymentDetailsPage />} />
            <Route path="payments/:id/receipt" element={<PaymentReceiptPage />} />
            <Route path="payments/:id/refund" element={<RefundPaymentPage />} />
            <Route path="attendance" element={<AttendancePage />} />
            <Route path="attendance/qr" element={<AttendanceQrPage />} />
            <Route path="kiosks" element={<KioskManagementPage />} />
            <Route path="engagement" element={<EngagementPage />} />
            <Route path="workout-consistency" element={<WorkoutConsistencyPage />} />
            <Route path="exercises" element={<ExerciseLibraryPage />} />
            <Route path="exercises/new" element={<ExerciseFormPage mode="create" />} />
            <Route path="exercises/:id" element={<ExerciseFormPage mode="details" />} />
            <Route path="exercises/:id/edit" element={<ExerciseFormPage mode="edit" />} />
            <Route path="workout-plans" element={<WorkoutPlanListPage />} />
            <Route path="workout-plans/new" element={<WorkoutPlanBuilderPage />} />
            <Route path="workout-plans/:id" element={<WorkoutPlanPreviewPage />} />
            <Route path="workout-plans/:id/edit" element={<WorkoutPlanBuilderPage />} />
            <Route path="workout-assignments" element={<WorkoutAssignmentPage />} />
            <Route path="reports" element={<ReportsPage />} />
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </Suspense>
  )
}
