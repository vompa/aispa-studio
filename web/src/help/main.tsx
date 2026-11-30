import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import '../index.css'
import './helpPage.css'
import { HelpApp } from './HelpApp'
import { installHelpScheme } from './helpScheme'

installHelpScheme()
createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <HelpApp />
  </StrictMode>,
)
