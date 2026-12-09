import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import '@fontsource-variable/nunito'
import { authSession } from './features/auth/auth-session'
import './index.css'
import App from './App.tsx'
import { FxProvider } from './shared/ui/sakura/FxProvider'

void authSession.initialize()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <BrowserRouter>
      <FxProvider>
        <App />
      </FxProvider>
    </BrowserRouter>
  </StrictMode>,
)
