import { Navigate, Route, Routes } from 'react-router'
import { AuthenticatedLayout } from '@/components/AuthenticatedLayout'
import { LoginPage } from '@/pages/LoginPage'
import { RepoPullRequestsPage } from '@/pages/RepoPullRequestsPage'
import { ReposPage } from '@/pages/ReposPage'
import { SettingsPage } from '@/pages/SettingsPage'

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<LoginPage />} />
      <Route element={<AuthenticatedLayout />}>
        <Route path="/repos" element={<ReposPage />} />
        <Route path="/repos/:owner/:name" element={<RepoPullRequestsPage />} />
        <Route path="/settings" element={<SettingsPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
