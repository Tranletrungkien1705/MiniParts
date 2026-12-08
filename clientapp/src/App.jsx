import React, { useCallback, useEffect, useState } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { setUnauthorizedHandler } from './api';
import { Layout } from './components/Layout';
import { LoginModal } from './components/LoginModal';
import { PartDrawer } from './components/PartDrawer';
import { DashboardPage } from './pages/DashboardPage';
import { PartsMasterPage } from './pages/PartsMasterPage';
import { CategoriesMasterPage, DealersMasterPage, SuppliersMasterPage, WarehousesBinsPage } from './pages/MasterDataPages';
import { PurchaseOrdersPage, ReorderPage } from './pages/PurchaseFlowPages';
import { CycleCountPage, TransfersPage, WorkshopReqPage } from './pages/OperationsFlowPages';
import { B2BOrdersPage, MovementsPage } from './pages/B2BAndMovementsPages';
import { ReportAgingPage, ReportStockoutPage, ReportValuationAbcPage } from './pages/BiReportsPages';
import { CoreReturnsPage, GrnReceivingPage } from './pages/GrnCorePages';
import { BinLotInventoryPage, FitmentSupersessionPage, PriceListsPage, ReferenceConfigPage } from './pages/ExtendedMastersPages';
import { ReportB2BArPage, ReportNxtTt200Page, ReportVendorWorkshopPage } from './pages/ExtendedBiPages';

function AppInner() {
  const [session, setSession] = useState({ authenticated: false, checked: false, name: null, email: null, roles: [] });
  const [loginOpen, setLoginOpen] = useState(false);
  const [loginNotice, setLoginNotice] = useState('');
  const [flashMsg, setFlashMsg] = useState(null);
  const [subbarActions, setSubbarActions] = useState(null);
  const [drawerSku, setDrawerSku] = useState(null);
  const [refreshTick, setRefreshTick] = useState(0);

  const flash = useCallback((ok, text) => {
    setFlashMsg({ ok, text });
    setTimeout(() => {
      setFlashMsg((cur) => (cur?.text === text ? null : cur));
    }, 5500);
  }, []);

  const fetchSession = useCallback(async () => {
    try {
      const r = await fetch('/api/auth/session', { credentials: 'same-origin' });
      if (r.ok) {
        const data = await r.json();
        setSession({ ...data, checked: true });
        return data;
      }
    } catch {}
    const fallback = { authenticated: false, checked: true, name: null, email: null, roles: [] };
    setSession(fallback);
    return fallback;
  }, []);

  useEffect(() => {
    setUnauthorizedHandler(() => {
      setSession((s) => ({ ...s, authenticated: false }));
      setLoginNotice('Phiên làm việc đã hết hạn. Vui lòng đăng nhập lại.');
      setLoginOpen(true);
    });
    fetchSession().then((sess) => {
      if (!sess.authenticated) setLoginOpen(true);
    });
  }, [fetchSession]);

  async function handleLogout() {
    try {
      await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' });
    } catch {}
    setSession({ authenticated: false, checked: true, name: null, email: null, roles: [] });
    setLoginNotice('');
    setLoginOpen(true);
  }

  async function handleLoggedIn(email) {
    const sess = await fetchSession();
    setLoginOpen(false);
    setLoginNotice('');
    flash(true, `Xin chào ${sess.name || email}!`);
    setRefreshTick((t) => t + 1);
  }

  const pageProps = {
    setSubbarActions,
    onOpenPart: (sku) => setDrawerSku(sku),
    flash,
  };

  return (
    <Layout
      session={session}
      onOpenLogin={() => {
        setLoginNotice('');
        setLoginOpen(true);
      }}
      onLogout={handleLogout}
      flashMsg={flashMsg}
      clearFlash={() => setFlashMsg(null)}
      flash={flash}
      subbarActions={session.authenticated ? subbarActions : <button type="button" className="btn sm" onClick={() => setLoginOpen(true)}>Đăng nhập hệ thống</button>}
    >
      {!session.checked ? (
        <div className="card muted">Đang kiểm tra phiên đăng nhập...</div>
      ) : !session.authenticated ? (
        <div className="card auth-gate">
          <div className="login-hero-mark" style={{ margin: '0 auto 14px' }}>
            MP
          </div>
          <h2 style={{ margin: '0 0 6px', fontSize: 18, fontWeight: 800 }}>
            MiniParts — Chuỗi cung ứng Phụ tùng OEM &amp; Kho Xưởng
          </h2>
          <p className="muted" style={{ margin: '0 0 18px' }}>
            Vui lòng đăng nhập bằng tài khoản MiniSSO để vận hành Danh mục OEM, Kho/Kệ Bin, PO NCC, Phiếu lĩnh RO, Điều chuyển &amp; Báo cáo BI.
          </p>
          <button type="button" className="btn" onClick={() => setLoginOpen(true)}>
            Đăng nhập bằng Email &amp; Mật khẩu
          </button>
        </div>
      ) : (
        <Routes key={refreshTick}>
          <Route path="/" element={<DashboardPage {...pageProps} />} />
          <Route path="/operations/reorder" element={<ReorderPage {...pageProps} />} />
          <Route path="/operations/purchase-orders" element={<PurchaseOrdersPage {...pageProps} />} />
          <Route path="/operations/grn" element={<GrnReceivingPage {...pageProps} />} />
          <Route path="/operations/workshop" element={<WorkshopReqPage {...pageProps} />} />
          <Route path="/operations/core-returns" element={<CoreReturnsPage {...pageProps} />} />
          <Route path="/operations/transfers" element={<TransfersPage {...pageProps} />} />
          <Route path="/operations/cycle-counts" element={<CycleCountPage {...pageProps} />} />
          <Route path="/operations/b2b-orders" element={<B2BOrdersPage {...pageProps} />} />
          <Route path="/operations/movements" element={<MovementsPage {...pageProps} />} />
          <Route path="/master/parts" element={<PartsMasterPage {...pageProps} />} />
          <Route path="/master/warehouses" element={<WarehousesBinsPage {...pageProps} />} />
          <Route path="/master/bin-lots" element={<BinLotInventoryPage {...pageProps} />} />
          <Route path="/master/suppliers" element={<SuppliersMasterPage {...pageProps} />} />
          <Route path="/master/dealers" element={<DealersMasterPage {...pageProps} />} />
          <Route path="/master/price-lists" element={<PriceListsPage {...pageProps} />} />
          <Route path="/master/fitment" element={<FitmentSupersessionPage {...pageProps} />} />
          <Route path="/master/categories" element={<CategoriesMasterPage {...pageProps} />} />
          <Route path="/master/config" element={<ReferenceConfigPage {...pageProps} />} />
          <Route path="/reports/nxt-tt200" element={<ReportNxtTt200Page {...pageProps} />} />
          <Route path="/reports/valuation-abc" element={<ReportValuationAbcPage {...pageProps} />} />
          <Route path="/reports/aging" element={<ReportAgingPage {...pageProps} />} />
          <Route path="/reports/stockout" element={<ReportStockoutPage {...pageProps} />} />
          <Route path="/reports/b2b-ar" element={<ReportB2BArPage {...pageProps} />} />
          <Route path="/reports/vendor-workshop" element={<ReportVendorWorkshopPage {...pageProps} />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      )}

      <PartDrawer
        sku={drawerSku}
        onClose={() => setDrawerSku(null)}
        onMutated={() => setRefreshTick((t) => t + 1)}
        flash={flash}
      />

      <LoginModal
        open={loginOpen}
        notice={loginNotice}
        onClose={() => setLoginOpen(false)}
        onLoggedIn={handleLoggedIn}
      />
    </Layout>
  );
}

export default function App() {
  return (
    <BrowserRouter>
      <AppInner />
    </BrowserRouter>
  );
}
