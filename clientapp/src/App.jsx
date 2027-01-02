import React, { useCallback, useEffect, useState } from 'react';
import { BrowserRouter, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { setUnauthorizedHandler } from './api';
import { getSsoOrigin, setSsoOrigin, ssoUrl } from './vinacore-ui/config/ssoOrigin';
import { Layout } from './components/Layout';
import { PartsPending } from './components/partsMotion.jsx';
import { PartDrawer } from './components/PartDrawer';
import { VinaCopilotDrawer } from './vinacore-ui/components/VinaCopilotDrawer.jsx';
import { VinaRowDetailHost } from './vinacore-ui/index.js';
import { DashboardPage } from './pages/DashboardPage';
import { PartsMasterPage } from './pages/PartsMasterPage';
import { identitySessionActor } from './pages/partIdentityModel.mjs';
import { CategoriesMasterPage, DealersMasterPage, SuppliersMasterPage, WarehousesBinsPage } from './pages/MasterDataPages';
import { PurchaseOrdersPage } from './pages/PurchaseFlowPages';
import { TransfersPage, WorkshopReqPage } from './pages/OperationsFlowPages';
import { B2BOrdersPage, MovementsPage } from './pages/B2BAndMovementsPages';
import { ReportAgingPage, ReportStockoutPage, ReportValuationAbcPage } from './pages/BiReportsPages';
import { CoreReturnsPage, GrnReceivingPage } from './pages/GrnCorePages';
import { BinLotInventoryPage, FitmentSupersessionPage, PriceListsPage, ReferenceConfigPage } from './pages/ExtendedMastersPages';
import { ReportB2BArPage, ReportNxtTt200Page, ReportVendorWorkshopPage } from './pages/ExtendedBiPages';
import {
  PpptPricingWorkflowPage,
  PpptWarehouseShippingPage,
  PpptPurchaseInvoicePage,
  PpptQuotationsArPage,
  PpptAccountingBoPage,
  PpptMastersSecurityPage,
} from './pages/PpptEnterprisePages';
import {
  ImportLogisticsPage,
  SmartWarehouseAndKitPage,
  QualityRecallAndEInvoicePage,
} from './pages/P2EnterprisePages';
import { PpptDocumentDetailPage } from './pages/PpptDocumentDetailPage';
const ApprovalMatrixPage = React.lazy(() => import('./pages/ApprovalMatrixPage'));
const ReplenishmentPlannerPage = React.lazy(() => import('./pages/ReplenishmentPlannerPage'));
const CycleCountSessionPage = React.lazy(() => import('./pages/CycleCountSessionPage'));
const AuditInspectorPage = React.lazy(() => import('./pages/AuditInspectorPage'));


// A phone rail slot, rather than a floating control over the stock-card form.
// Only this app's closed-shadow launcher consumes these inherited rail values.
const PARTS_PHONE_COPILOT_CSS = `
@supports selector(:has(*)) {
  @media (min-width:320px) and (max-width:390px) {
    .vc-copilot-fab {
      top:var(--parts-phone-copilot-top,52px); bottom:auto;
      right:max(10px,env(safe-area-inset-right,0px));
      width:44px; min-width:44px; height:44px; min-height:44px;
      box-sizing:border-box; padding:0; border-radius:12px;
      z-index:var(--parts-phone-copilot-layer,61);
      background:#263d60; color:#f6f9ff; border:1px solid #849cbe; box-shadow:none;
    }
    .vc-copilot-fab:hover { background:#304f80; }
    .vc-copilot-fab:focus-visible { outline:2px solid #f5cf83; outline-offset:2px; }
  }
}
`;

function AppInner() {
  const location = useLocation();
  const [session, setSession] = useState({
    authenticated: false,
    checked: false,
    name: null,
    email: null,
    tenant: null,
    roles: [],
    ssoAuthority: getSsoOrigin(),
    ssoLoginUrl: '/api/auth/sso/login',
    ssoRegisterUrl: ssoUrl('/register'),
    ssoPortalUrl: ssoUrl('/portal'),
  });
  // Catalog-only ownership latch. Native auth continues unchanged; a revocation event requires the next native session mount.
  const [catalogOwnerRevoked, setCatalogOwnerRevoked] = useState(false);
  useEffect(() => {
    const revoke = () => setCatalogOwnerRevoked(true);
    window.addEventListener('vina:auth-changed', revoke);
    return () => window.removeEventListener('vina:auth-changed', revoke);
  }, []);
  const catalogActor = catalogOwnerRevoked ? null : identitySessionActor(session);
  const [flashMsg, setFlashMsg] = useState(null);
  const [subbarActions, setSubbarActions] = useState(null);
  const [pageExport, setPageExport] = useState(null);
  const [drawerSku, setDrawerSku] = useState(null);
  const [drawerHistory, setDrawerHistory] = useState(true);
  const [refreshTick, setRefreshTick] = useState(0);

  const flash = useCallback((ok, text) => {
    setFlashMsg({ ok, text });
    setTimeout(() => {
      setFlashMsg((cur) => (cur?.text === text ? null : cur));
    }, 5500);
  }, []);

  const startSsoLogin = useCallback(() => {
    const returnTo = `${window.location.pathname}${window.location.search}${window.location.hash}`;
    const base = session?.ssoLoginUrl || '/api/auth/sso/login';
    window.location.assign(`${base}?returnTo=${encodeURIComponent(returnTo)}`);
  }, [session?.ssoLoginUrl]);

  const fetchSession = useCallback(async () => {
    try {
      const r = await fetch('/api/auth/session', { credentials: 'same-origin' });
      if (r.ok) {
        const data = await r.json();
        if (data?.ssoAuthority) setSsoOrigin(data.ssoAuthority);
        setSession((prev) => ({ ...prev, ...data, checked: true }));
        return data;
      }
    } catch (err) {
      console.warn('[MiniParts] Không kiểm tra được phiên SSO:', err);
    }
    const fallback = {
      authenticated: false,
      checked: true,
      name: null,
      email: null,
      tenant: null,
      roles: [],
      ssoAuthority: getSsoOrigin(),
      ssoLoginUrl: '/api/auth/sso/login',
      ssoRegisterUrl: ssoUrl('/register'),
      ssoPortalUrl: ssoUrl('/portal'),
    };
    setSession(fallback);
    return fallback;
  }, []);

  const [ssoError, setSsoError] = useState('');

  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const ssoErr = params.get('sso_error');
    if (ssoErr) {
      setSsoError(ssoErr);
      flash(false, `Đăng nhập tập trung MiniSSO chưa hoàn tất (${ssoErr}). Vui lòng bấm Đăng nhập MiniSSO để thử lại.`);
      params.delete('sso_error');
      const clean = `${window.location.pathname}${params.toString() ? `?${params}` : ''}${window.location.hash}`;
      window.history.replaceState({}, '', clean);
    }
  }, [flash]);

  const ssoRetrying = Boolean(
    ssoError &&
      (() => {
        try {
          return sessionStorage.getItem('vc_sso_retried') !== '1';
        } catch {
          return false;
        }
      })()
  );

  // Auto-redirect directly to centralized MiniSSO Login when unauthenticated (ZERO sidebar menu, ZERO login popup)
  useEffect(() => {
    if (session.authenticated) {
      try { sessionStorage.removeItem('vc_sso_retried'); } catch (err) { console.warn('[MiniParts] sessionStorage unavailable:', err); }
      return;
    }
    if (!session.checked) return;
    if (!ssoError) {
      startSsoLogin();
      return;
    }
    try {
      if (sessionStorage.getItem('vc_sso_retried') !== '1') {
        const t = setTimeout(() => {
          try { sessionStorage.setItem('vc_sso_retried', '1'); } catch (err) { console.warn('[MiniParts] sessionStorage unavailable:', err); }
          startSsoLogin();
        }, 1200);
        return () => clearTimeout(t);
      }
    } catch (err) {
      console.warn('[MiniParts] sessionStorage unavailable:', err);
    }
  }, [session.checked, session.authenticated, ssoError, startSsoLogin]);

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
    } catch (err) {
      console.warn('[MiniParts] Lỗi đăng xuất SSO:', err);
      flash(false, 'Đăng xuất SSO gặp sự cố, vui lòng thử lại.');
    }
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
    onOpenPart: (sku, opts) => {
      setDrawerHistory(opts?.history !== false);
      setDrawerSku(sku);
    },
    flash,
  };

  // Full-page unauthenticated gate: NEVER show sidebar menu or login popup before authenticating
  if (!session.checked || (!session.authenticated && (!ssoError || ssoRetrying))) {
    return (
      <PartsPending full scene="session" label="Đang đồng bộ phiên đăng nhập tập trung MiniSSO…" />
    );
  }

  if (!session.authenticated) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', padding: 20 }}>
        <div className="card" style={{ maxWidth: 480, width: '100%', textAlign: 'center', padding: 28, margin: 0 }}>
          <div className="login-hero-mark" style={{ margin: '0 auto 14px' }}>MP</div>
          <h2 style={{ margin: '0 0 8px', fontSize: 19, fontWeight: 800 }}>Đăng nhập tập trung MiniSSO</h2>
          <p className="muted" style={{ margin: '0 0 18px', lineHeight: 1.55 }}>
            Phiên đăng nhập chưa hoàn tất ({ssoError}). Bấm bên dưới để xác thực một lần (SSO) trên MiniSSO.
          </p>
          <div style={{ display: 'flex', gap: 10, justifyContent: 'center', flexWrap: 'wrap' }}>
            <button type="button" className="btn" onClick={startSsoLogin} style={{ minWidth: 210 }}>
              Đăng nhập qua MiniSSO
            </button>
          </div>
        </div>
      </div>
    );
  }

  return (
    <>
      <VinaRowDetailHost />
      <Layout
        session={session}
        onStartSsoLogin={startSsoLogin}
        onLogout={handleLogout}
        flashMsg={flashMsg}
        clearFlash={() => setFlashMsg(null)}
        flash={flash}
        pageExport={pageExport}
        subbarActions={subbarActions}
      >
        <Routes key={refreshTick}>
          <Route path="/" element={<DashboardPage {...pageProps} />} />
          <Route path="/replenishment" element={<React.Suspense fallback={<PartsPending label="Đang tải Hoạch định tái đặt hàng…" />}><ReplenishmentPlannerPage {...pageProps} /></React.Suspense>} />
          <Route path="/operations/reorder" element={<React.Suspense fallback={<PartsPending label="Đang tải Hoạch định tái đặt hàng…" />}><ReplenishmentPlannerPage {...pageProps} /></React.Suspense>} />
          <Route path="/operations/purchase-orders" element={<PurchaseOrdersPage {...pageProps} />} />
          <Route path="/operations/grn" element={<GrnReceivingPage {...pageProps} />} />
          <Route path="/operations/workshop" element={<WorkshopReqPage {...pageProps} />} />
          <Route path="/operations/core-returns" element={<CoreReturnsPage {...pageProps} />} />
          <Route path="/operations/transfers" element={<TransfersPage {...pageProps} />} />
          <Route path="/cycle-counts" element={<React.Suspense fallback={<PartsPending label="Đang tải Phiên kiểm kê chu kỳ…" />}><CycleCountSessionPage {...pageProps} /></React.Suspense>} />
          <Route path="/operations/cycle-counts" element={<React.Suspense fallback={<PartsPending label="Đang tải Phiên kiểm kê chu kỳ…" />}><CycleCountSessionPage {...pageProps} /></React.Suspense>} />
          <Route path="/audit-trail" element={<React.Suspense fallback={<PartsPending label="Đang tải Nhật ký Kiểm toán Diff…" />}><AuditInspectorPage {...pageProps} /></React.Suspense>} />
          <Route path="/operations/b2b-orders" element={<B2BOrdersPage {...pageProps} />} />
          <Route path="/operations/movements" element={<MovementsPage {...pageProps} movementActor={catalogActor} />} />
          <Route path="/master/parts" element={<PartsMasterPage {...pageProps} catalogActor={catalogActor} />} />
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
          <Route path="/pppt/pricing-requests" element={<PpptPricingWorkflowPage {...pageProps} />} />
          <Route path="/pppt/warehouse-shipping" element={<PpptWarehouseShippingPage {...pageProps} />} />
          <Route path="/pppt/purchase-invoices" element={<PpptPurchaseInvoicePage {...pageProps} />} />
          <Route path="/pppt/quotations-ar" element={<PpptQuotationsArPage {...pageProps} />} />
          <Route path="/pppt/accounting-bo" element={<PpptAccountingBoPage {...pageProps} />} />
          <Route path="/pppt/masters-security" element={<PpptMastersSecurityPage {...pageProps} />} />
          <Route path="/pppt/:docType/new" element={<PpptDocumentDetailPage namespace="pppt" mode="new" {...pageProps} />} />
          <Route path="/pppt/:docType/:id" element={<PpptDocumentDetailPage namespace="pppt" mode="detail" {...pageProps} />} />
          <Route path="/p2/import-logistics" element={<ImportLogisticsPage {...pageProps} />} />
          <Route path="/p2/warehouse-kits" element={<SmartWarehouseAndKitPage {...pageProps} />} />
          <Route path="/p2/quality-recall" element={<QualityRecallAndEInvoicePage {...pageProps} />} />
          <Route path="/p2/:docType/new" element={<PpptDocumentDetailPage namespace="p2" mode="new" {...pageProps} />} />
          <Route path="/p2/:docType/:id" element={<PpptDocumentDetailPage namespace="p2" mode="detail" {...pageProps} />} />
          <Route path="/approval-matrix" element={<React.Suspense fallback={<PartsPending label="Đang tải Ma trận Duyệt đa cấp…" />}><ApprovalMatrixPage {...pageProps} /></React.Suspense>} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>

        <PartDrawer
          sku={drawerSku}
          showHistory={drawerHistory}
          onClose={() => setDrawerSku(null)}
          onMutated={() => setRefreshTick((t) => t + 1)}
          flash={flash}
        />
      </Layout>

      <VinaCopilotDrawer
        launcherCss={PARTS_PHONE_COPILOT_CSS}
        key={session?.email || 'guest'}
        apiBase=""
        botName="PartsCopilot"
        ssoLoginUrl="/api/auth/sso/login"
        roleLabel={(session?.roles && session.roles.join(', ')) || 'Thủ kho phụ tùng · Mua hàng chính hãng · Cố vấn dịch vụ'}
        providerLabel="Trợ lý AI · Nội bộ"
        welcomeMessage="Xin chào! Tôi là PartsCopilot — hỗ trợ tra cứu tồn kho & vị trí kệ, truy vết chuỗi mã phụ tùng thay thế, cảnh báo dưới định mức đặt hàng và lập Đề xuất mua hàng."
        suggestedPrompts={[
          'Kiểm tra tồn kho và vị trí kệ mã PT-BRAKE-PAD',
          'Truy vết chuỗi mã phụ tùng thay thế cho 58101-OLD',
          'Danh sách cảnh báo phụ tùng dưới định mức cần đặt hàng',
          'Lập đề xuất mua hàng cho các mã dưới định mức nhà cung cấp NCC-BOSCH',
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
