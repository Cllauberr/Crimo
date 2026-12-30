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
import { paths } from './paths'
import { OldContactsPage } from './reactivation/OldContactsPage'
import { PilotReportPage } from './reports/PilotReportPage'
import { TodayPage } from './today/TodayPage'

export function App() {
  return (
    <Routes>
      <Route path={paths.login} element={<LoginPage />} />
      <Route element={<RequireSession />}>
        <Route element={<AppLayout />}>
          <Route path={paths.today} element={<TodayPage />} />
          <Route path={paths.pilotReport} element={<PilotReportPage />} />
          <Route path={paths.contacts} element={<ContactListPage />} />
          <Route path={paths.newContact} element={<NewContactPage />} />
          <Route path={paths.oldContacts} element={<OldContactsPage />} />
          <Route path={paths.importContacts} element={<ImportPage />} />
          <Route path={paths.exportContacts} element={<ExportPage />} />
          <Route path={paths.contact(':contactId')} element={<ContactPage />} />
          <Route path={paths.editContact(':contactId')} element={<EditContactPage />} />
          <Route path={paths.properties} element={<PropertyListPage />} />
          <Route path={paths.newProperty} element={<PropertyPage />} />
          <Route path={paths.property(':propertyId')} element={<PropertyPage />} />
          <Route path={paths.faqs} element={<FaqListPage />} />
          <Route path={paths.newFaq} element={<FaqPage />} />
          <Route path={paths.faq(':faqId')} element={<FaqPage />} />
          <Route path="*" element={<Navigate to={paths.today} replace />} />
        </Route>
      </Route>
    </Routes>
  )
}
