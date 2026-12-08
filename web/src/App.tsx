import { useState } from 'react';
import { useAuth } from './context/AuthContext';
import { AddCropPage } from './pages/AddCropPage';
import { LoginPage } from './pages/LoginPage';
import { OfficerDashboard } from './pages/OfficerDashboard';
import { TodayPricesPage } from './pages/TodayPricesPage';

type Tab = 'prices' | 'work';

export default function App() {
  const { user, logout } = useAuth();
  const [tab, setTab] = useState<Tab>('prices');
  const [crop, setCrop] = useState<string>();

  if (!user) return <LoginPage />;
  const isOfficer = user.role === 'Officer';

  const tabButton = (id: Tab, label: string) => (
    <button className={`btn ${tab === id ? 'btn-primary' : 'btn-ghost'}`} onClick={() => setTab(id)}>{label}</button>
  );

  return (
    <>
      <nav className="topbar">
        <strong>Fair-Price Agent</strong>
        {tabButton('prices', "Today's prices")}
        {tabButton('work', isOfficer ? 'Price approvals' : 'Add a crop')}
        <span className="muted spacer">{user.fullName}</span>
        <button className="btn btn-secondary" onClick={() => { setTab('prices'); logout(); }}>Sign out</button>
      </nav>
      {tab === 'prices' ? (
        <TodayPricesPage onListProduce={name => { setCrop(name); setTab('work'); }} />
      ) : isOfficer ? (
        <OfficerDashboard />
      ) : (
        <AddCropPage initialCrop={crop} />
      )}
    </>
  );
}
