import { Navigate, Route, Routes } from 'react-router'
import { LoginPage } from './auth/LoginPage'
import { RequireSession } from './auth/RequireSession'
import { ContactListPage } from './contacts/ContactListPage'
import { ContactPage } from './contacts/ContactPage'
import { EditContactPage } from './contacts/EditContactPage'
import { NewContactPage } from './contacts/NewContactPage'
import { AppLayout } from './layout/AppLayout'
import { TodayPage } from './today/TodayPage'

export function App() {
  return (
    <Routes>
      <Route path="/entrar" element={<LoginPage />} />
      <Route element={<RequireSession />}>
        <Route element={<AppLayout />}>
          <Route path="/hoje" element={<TodayPage />} />
          <Route path="/clientes" element={<ContactListPage />} />
          <Route path="/clientes/novo" element={<NewContactPage />} />
          <Route path="/clientes/:contactId" element={<ContactPage />} />
          <Route path="/clientes/:contactId/editar" element={<EditContactPage />} />
          <Route path="*" element={<Navigate to="/hoje" replace />} />
        </Route>
      </Route>
    </Routes>
  )
}
