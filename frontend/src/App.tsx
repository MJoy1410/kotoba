import { Navigate, Route, Routes } from 'react-router-dom'
import {
  AuthPage,
  GoogleCallbackPage,
  RequireAuth,
  SessionWait,
} from './features/auth/AuthPages'
import {
  AccountPage,
  LearningPage,
  MemberLayout,
} from './features/auth/MemberPages'
import { useAuth } from './features/auth/use-auth'
import './App.css'
import './features/auth/study-scene.css'
import { AdminUsersPage } from './features/admin/AdminUsersPage'
import { CurriculumAdminPage } from './features/curriculum/CurriculumAdminPage'
import { VocabularyAdminPage } from './features/curriculum/VocabularyAdminPage'
import { LessonContentAdminPage } from './features/curriculum/LessonContentAdminPage'
import { Brand } from './shared/ui/Brand'
import './shared/styles/components.css'
import './shared/layout/member-shell.css'
import { RouteFocus } from './shared/layout/RouteFocus'

function Home() {
  const auth = useAuth()
  if (auth.status === 'checking') return <SessionWait />
  return (
    <Navigate
      replace
      to={auth.status === 'authenticated' ? '/learn' : '/login'}
    />
  )
}

export default function App() {
  return (
    <>
      <RouteFocus />
      <a className="skip-link" href="#main">
        Đến nội dung chính
      </a>
      <Routes>
        <Route path="/" element={<Home />} />
        <Route path="/login" element={<AuthPage key="login" mode="login" />} />
        <Route
          path="/register"
          element={<AuthPage key="register" mode="register" />}
        />
        <Route path="/auth/callback" element={<GoogleCallbackPage />} />
        <Route element={<RequireAuth />}>
          <Route element={<MemberLayout />}>
            <Route path="/learn" element={<LearningPage />} />
            <Route path="/account" element={<AccountPage />} />
            <Route path="/admin/users" element={<AdminUsersPage />} />
            <Route path="/admin/courses" element={<CurriculumAdminPage key="courses" />} />
            <Route path="/admin/courses/:courseId/lessons" element={<CurriculumAdminPage key="lessons" />} />
            <Route path="/admin/vocabulary" element={<VocabularyAdminPage />} />
            <Route path="/admin/lessons/:lessonId/content" element={<LessonContentAdminPage />} />
          </Route>
        </Route>
        <Route
          path="*"
          element={
            <div className="standalone">
              <Brand />
              <main id="main" tabIndex={-1}>
                <h1>Chưa tìm thấy trang này</h1>
                <p>Hãy quay lại góc học tập của bạn.</p>
                <a className="text-link" href="/">
                  Về Kotoba
                </a>
              </main>
            </div>
          }
        />
      </Routes>
    </>
  )
}
