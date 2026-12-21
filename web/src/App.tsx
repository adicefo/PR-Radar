import { lazy } from 'react'
import { createBrowserRouter, Navigate, RouterProvider } from 'react-router'
import { AuthenticatedLayout } from '@/components/AuthenticatedLayout'
import { RouteErrorPage } from '@/components/RouteErrorPage'
import { LoginPage } from '@/pages/LoginPage'
import { ReposPage } from '@/pages/ReposPage'

// The pages people open after the repo list load in their own chunks, which keeps the first download small.
// AuthenticatedLayout shows a loading state while one loads.
const RepoPullRequestsPage = lazy(() =>
  import('@/pages/RepoPullRequestsPage').then((module) => ({ default: module.RepoPullRequestsPage })),
)
const SettingsPage = lazy(() => import('@/pages/SettingsPage').then((module) => ({ default: module.SettingsPage })))

// A data router, because only it supports errorElement: a page that throws shows an error instead of a blank screen.
const router = createBrowserRouter([
  {
    errorElement: <RouteErrorPage fullPage />,
    children: [
      { path: '/', element: <LoginPage /> },
      {
        element: <AuthenticatedLayout />,
        children: [
          {
            // Inside the layout, so the header stays usable when a page fails.
            errorElement: <RouteErrorPage />,
            children: [
              { path: '/repos', element: <ReposPage /> },
              { path: '/repos/:owner/:name', element: <RepoPullRequestsPage /> },
              { path: '/settings', element: <SettingsPage /> },
            ],
          },
        ],
      },
      { path: '*', element: <Navigate to="/" replace /> },
    ],
  },
])

export default function App() {
  return <RouterProvider router={router} />
}
