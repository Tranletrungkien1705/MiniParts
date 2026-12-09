import React, { useCallback, useEffect, useState } from 'react';
import { BrowserRouter, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { setUnauthorizedHandler } from './api';
import { Layout } from './components/Layout';
import { PartDrawer } from './components/PartDrawer';
import { VinaCopilotDrawer } from './vinacore-ui/components/VinaCopilotDrawer.jsx';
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
  const location = useLocation();
  const [session, setSession] = useState({
    authenticated: false,
    checked: false,
    name: null,
    email: null,
    tenant: null,
    roles: [],
    ssoAuthority: 'https://minisso.onrender.com',
    ssoLoginUrl: '/api/auth/sso/login',
    ssoRegisterUrl: 'https://minisso.onrender.com/register',
    ssoPortalUrl: 'https://minisso.onrender.com/portal',
  });
  const [flashMsg, setFlashMsg] = useState(null);
  const [subbarActions, setSubbarActions] = useState(null);
  const [pageExport, setPageExport] = useState(null);
  const [drawerSku, setDrawerSku] = useState(null);
  const [refreshTick, setRefreshTick] = useState(0);

  const flash = useCallback((ok, text) => {
    setFlashMsg({ ok, text });
    setTimeout(() => {
      setFlashMsg((cur) => (cur?.text === text ? null : cur));
    }, 5500);
  }, []);

  const startSsoLogin = useCallback(() => {
    const returnTo = `${window.location.pathname}${window.location.search}`;
    const base = session?.ssoLoginUrl || '/api/auth/sso/login';
    window.location.assign(`${base}?returnTo=${encodeURIComponent(returnTo)}`);
  }, [session?.ssoLoginUrl]);

  const fetchSession = useCallback(async () => {
    try {
      const r = await fetch('/api/auth/session', { credentials: 'same-origin' });
      if (r.ok) {
        const data = await r.json();
        setSession((prev) => ({ ...prev, ...data, checked: true }));
        return data;
      }
    } catch {}
    const fallback = {
      authenticated: false,
      checked: true,
      name: null,
      email: null,
      tenant: null,
      roles: [],
      ssoAuthority: 'https://minisso.onrender.com',
      ssoLoginUrl: '/api/auth/sso/login',
      ssoRegisterUrl: 'https://minisso.onrender.com/register',
      ssoPortalUrl: 'https://minisso.onrender.com/portal',
    };
    setSession(fallback);
    return fallback;
  }, []);

  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const ssoErr = params.get('sso_error');
    if (ssoErr) {
      flash(false, `Đăng nhập tập trung MiniSSO chưa hoàn tất (${ssoErr}). Vui lòng bấm Đăng nhập MiniSSO để thử lại.`);
      params.delete('sso_error');
      const clean = `${window.location.pathname}${params.toString() ? `?${params}` : ''}`;
      window.history.replaceState({}, '', clean);
    }
  }, [flash]);

  // Clear previous screen's export config & subbar actions whenever route changes
  useEffect(() => {
    setPageExport(null);
    setSubbarActions(null);
  }, [location.pathname]);

  useEffect(() => {
    setUnauthorizedHandler(() => {
      setSession((s) => ({ ...s, authenticated: false }));
      flash(false, 'Phiên làm việc đã hết hạn. Vui lòng đăng nhập lại qua MiniSSO.');
    });
    fetchSession();
  }, [fetchSession, flash]);

  async function handleLogout() {
    let ssoLogoutUrl = null;
    try {
      const res = await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' });
      const data = await res.json().catch(() => ({}));
      ssoLogoutUrl = data?.ssoLogoutUrl || null;
    } catch {}
    setSession((prev) => ({ ...prev, authenticated: false, checked: true, name: null, email: null, tenant: null, roles: [] }));
    if (ssoLogoutUrl) {
      window.location.assign(ssoLogoutUrl);
    }
  }

  const extractText = (node) => {
    if (node == null || typeof node === 'boolean') return '';
    if (typeof node === 'string' || typeof node === 'number') return String(node);
    if (Array.isArray(node)) return node.map(extractText).join(' ');
    if (React.isValidElement(node)) return extractText(node.props?.children);
    return '';
  };

  const setSubbarActionsFromPage = useCallback((node) => {
    if (!node) {
      setSubbarActions(null);
      setPageExport(null);
      return;
    }
    const rawList = React.isValidElement(node) && node.type === React.Fragment
      ? React.Children.toArray(node.props?.children)
      : React.Children.toArray(node);

    let onExportExcel = null;
    let onExportPdf = null;
    const kept = [];

    for (const child of rawList) {
      if (React.isValidElement(child) && child.type === 'button' && typeof child.props?.onClick === 'function') {
        const label = extractText(child.props.children).toLowerCase();
        if ((label.includes('excel') || label.includes('.xlsx')) && !onExportExcel) {
          onExportExcel = () => Promise.resolve(child.props.onClick());
          continue;
        }
        if (label.includes('pdf') && !onExportPdf) {
          onExportPdf = () => Promise.resolve(child.props.onClick());
          continue;
        }
      }
      kept.push(child);
    }

    setSubbarActions(kept.length > 0 ? <>{kept}</> : null);
    if (onExportExcel || onExportPdf) {
      setPageExport({ onExportExcel, onExportPdf });
    }
  }, []);

  const pageProps = {
    setSubbarActions: setSubbarActionsFromPage,
    setPageExport,
    onOpenPart: (sku) => setDrawerSku(sku),
    flash,
  };

  return (
    <>
      <Layout
        session={session}
        onStartSsoLogin={startSsoLogin}
        onLogout={handleLogout}
        flashMsg={flashMsg}
        clearFlash={() => setFlashMsg(null)}
        flash={flash}
        pageExport={pageExport}
        subbarActions={
          session.authenticated ? (
            subbarActions
          ) : (
            <button type="button" className="btn sm" onClick={startSsoLogin}>
              Đăng nhập MiniSSO
            </button>
          )
        }
      >
        {!session.checked ? (
          <div className="card muted">Đang đồng bộ phiên định danh tập trung MiniSSO...</div>
        ) : !session.authenticated ? (
          <div className="card auth-gate" style={{ maxWidth: 520, margin: '40px auto', textAlign: 'center', padding: 28 }}>
            <div className="login-hero-mark" style={{ margin: '0 auto 14px' }}>
              MP
            </div>
            <h2 style={{ margin: '0 0 8px', fontSize: 19, fontWeight: 800 }}>
              MiniParts — Chuỗi cung ứng Phụ tùng OEM &amp; Kho Xưởng
            </h2>
            <p className="muted" style={{ margin: '0 0 20px', lineHeight: 1.55 }}>
              Hệ thống sử dụng <strong>MiniSSO Tập trung</strong> để quản trị Tài khoản &amp; Tổ chức dùng chung cho toàn bộ hệ sinh thái VinaCore. Nếu bạn đã đăng nhập trên MiniSSO, hệ thống sẽ tự động kết nối trong 1 lần bấm.
            </p>
            <div style={{ display: 'flex', gap: 10, justifyContent: 'center', flexWrap: 'wrap' }}>
              <button type="button" className="btn" onClick={startSsoLogin} style={{ minWidth: 220 }}>
                Đăng nhập tập trung qua MiniSSO
              </button>
              <a
                href={session.ssoRegisterUrl || 'https://minisso.onrender.com/register'}
                className="btn ghost"
                style={{ textDecoration: 'none' }}
              >
                Đăng ký tài khoản mới (Lần đầu)
              </a>
            </div>
            <div style={{ marginTop: 14, fontSize: 12.5 }}>
              <a href={session.ssoPortalUrl || 'https://minisso.onrender.com/portal'} className="muted" style={{ textDecoration: 'underline' }}>
                ← Quay lại Cổng 39 Ứng dụng VinaCore
              </a>
            </div>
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
      </Layout>

      <VinaCopilotDrawer
        key={session?.email || 'guest'}
        apiBase=""
        botName="PartsCopilot"
        ssoLoginUrl="/api/auth/sso/login"
        roleLabel={(session?.roles && session.roles.join(', ')) || 'Thủ kho PT · Mua hàng OEM · Cố vấn DV'}
        providerLabel="Gemini AI · Hybrid"
        welcomeMessage="Xin chào! Tôi là PartsCopilot — tra cứu tồn kho & kệ Bin, truy vết chuỗi mã thay thế OEM, cảnh báo dưới ROP và lập Đề xuất Mua hàng PR (qua Thẻ Xác Nhận)."
        suggestedPrompts={[
          'Kiểm tra tồn kho và vị trí kệ Bin mã PT-BRAKE-PAD',
          'Truy vết chuỗi mã thay thế OEM cho 58101-OLD',
          'Danh sách cảnh báo phụ tùng dưới định mức ROP cần đặt hàng',
          'Lập đề xuất mua hàng PR cho các mã dưới ROP nhà cung cấp NCC-BOSCH',
        ]}
        onActionConfirmed={() => setRefreshTick((t) => t + 1)}
      />
    </>
  );
}

export default function App() {
  return (
    <BrowserRouter>
      <AppInner />
    </BrowserRouter>
  );
}
