import { Navigate, Route, Routes } from 'react-router'
import { AuthenticatedLayout } from '@/components/AuthenticatedLayout'
import { LoginPage } from '@/pages/LoginPage'
import { ReposPage } from '@/pages/ReposPage'

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<LoginPage />} />
      <Route element={<AuthenticatedLayout />}>
        <Route path="/repos" element={<ReposPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
