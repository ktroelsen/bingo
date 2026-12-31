import { Navigate, Route, Routes } from 'react-router';
import { useAuth } from './auth';
import Layout from './components/Layout';
import Admin from './pages/Admin';
import BoardPage from './pages/BoardPage';
import Boards from './pages/Boards';
import Home from './pages/Home';
import Join from './pages/Join';
import WordList from './pages/WordList';
import WordsPage from './pages/WordsPage';
import { StateProvider } from './state';

export default function App() {
  const { user, loading } = useAuth();
  if (loading) return null;
  if (!user) return <Join />;
  return (
    <StateProvider>
      <Routes>
        <Route element={<Layout />}>
          <Route index element={<Home />} />
          <Route path="plader" element={<Boards />} />
          <Route path="plade/:id" element={<BoardPage />} />
          <Route path="ord" element={<WordsPage />} />
          <Route path="admin" element={<Admin />} />
          <Route path="admin/ord" element={<WordList />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Route>
      </Routes>
    </StateProvider>
  );
}
