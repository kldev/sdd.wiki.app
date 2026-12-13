import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { Toaster } from '@/components/ui/sonner'
import { SessionGate } from '@/app/session'
import './index.css'
import App from './App.tsx'

// refused calls (ApiError) are answers, not network trouble: do not retry them
const queryClient = new QueryClient({
  defaultOptions: { queries: { retry: (count, error) => !('status' in error) && count < 2, refetchOnWindowFocus: false } },
})

const root = document.getElementById('root')
if (root) {
  createRoot(root).render(
    <StrictMode>
      <QueryClientProvider client={queryClient}>
        <SessionGate>
          <App />
        </SessionGate>
        <Toaster richColors position="top-right" />
      </QueryClientProvider>
    </StrictMode>,
  )
}
