import { Navigate, Route, Routes } from 'react-router'
import { LoginPage } from './auth/LoginPage'
import { RequireSession } from './auth/RequireSession'
import { ContactListPage } from './contacts/ContactListPage'
import { ContactPage } from './contacts/ContactPage'
import { EditContactPage } from './contacts/EditContactPage'
import { NewContactPage } from './contacts/NewContactPage'
import { ExportPage } from './exports/ExportPage'
import { ImportPage } from './imports/ImportPage'
import { FaqListPage } from './knowledge/FaqListPage'
import { FaqPage } from './knowledge/FaqPage'
import { PropertyListPage } from './knowledge/PropertyListPage'
import { PropertyPage } from './knowledge/PropertyPage'
import { AppLayout } from './layout/AppLayout'
import { OldContactsPage } from './reactivation/OldContactsPage'
import { PilotReportPage } from './reports/PilotReportPage'
import { TodayPage } from './today/TodayPage'

export function App() {
  return (
    <Routes>
      <Route path="/entrar" element={<LoginPage />} />
      <Route element={<RequireSession />}>
        <Route element={<AppLayout />}>
          <Route path="/hoje" element={<TodayPage />} />
          <Route path="/hoje/indicadores" element={<PilotReportPage />} />
          <Route path="/clientes" element={<ContactListPage />} />
          <Route path="/clientes/novo" element={<NewContactPage />} />
          <Route path="/clientes/antigos" element={<OldContactsPage />} />
          <Route path="/clientes/importar" element={<ImportPage />} />
          <Route path="/clientes/baixar" element={<ExportPage />} />
          <Route path="/clientes/:contactId" element={<ContactPage />} />
          <Route path="/clientes/:contactId/editar" element={<EditContactPage />} />
          <Route path="/imoveis" element={<PropertyListPage />} />
          <Route path="/imoveis/novo" element={<PropertyPage />} />
          <Route path="/imoveis/:propertyId" element={<PropertyPage />} />
          <Route path="/perguntas" element={<FaqListPage />} />
          <Route path="/perguntas/novo" element={<FaqPage />} />
          <Route path="/perguntas/:faqId" element={<FaqPage />} />
          <Route path="*" element={<Navigate to="/hoje" replace />} />
        </Route>
      </Route>
    </Routes>
  )
}
