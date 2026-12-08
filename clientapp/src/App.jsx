import React, { useCallback, useEffect, useState } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { setUnauthorizedHandler } from './api';
import { Layout } from './components/Layout';
import { LoginModal } from './components/LoginModal';
import { PartDrawer } from './components/PartDrawer';
import { VinaCopilotDrawer } from './vinacore-ui/components/VinaCopilotDrawer.jsx';
import {
  VinaConsentCheckbox,
  validateVinaConsentState,
  submitVinaConsent,
} from './vinacore-ui/components/VinaConsentCheckbox.jsx';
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
  const [privacyOpen, setPrivacyOpen] = useState(false);
  const [privTier1, setPrivTier1] = useState(false);
  const [privTier2, setPrivTier2] = useState(true);
  const [privErr, setPrivErr] = useState('');
  const [privSaving, setPrivSaving] = useState(false);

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
    <>
    <Layout
      session={session}
      onOpenLogin={() => {
        setLoginNotice('');
        setLoginOpen(true);
      }}
      onOpenPrivacy={() => {
        setPrivErr('');
        setPrivacyOpen(true);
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

    {privacyOpen && (
      <div className="modal-bg" onClick={(e) => e.target === e.currentTarget && setPrivacyOpen(false)}>
        <div className="modal sm" role="dialog" aria-modal="true">
          <div className="modal-head">
            <h2>Đồng thuận Dữ liệu Cá nhân (NĐ 13/2023)</h2>
            <button type="button" className="btn xs gray" onClick={() => setPrivacyOpen(false)}>Đóng</button>
          </div>
          <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            <VinaConsentCheckbox
              consentProfileAndLogin={privTier1}
              consentPreferencesAndAiHistory={privTier2}
              onChangeTier1={(v) => { setPrivTier1(v); if (v) setPrivErr(''); }}
              onChangeTier2={setPrivTier2}
              showError={Boolean(privErr)}
              disabled={privSaving}
            />
            {privErr && <div className="login-err">{privErr}</div>}
          </div>
          <div className="modal-foot">
            <button type="button" className="btn gray sm" onClick={() => setPrivacyOpen(false)}>Hủy</button>
            <button
              type="button"
              className="btn sm"
              disabled={!privTier1 || privSaving}
              onClick={async () => {
                const chk = validateVinaConsentState(privTier1);
                if (!chk.valid) {
                  setPrivErr(chk.message);
                  return;
                }
                setPrivSaving(true);
                try {
                  await submitVinaConsent('', {
                    userId: session?.email || 'guest-miniparts',
                    email: session?.email || undefined,
                    fullName: session?.name || 'Người dùng MiniParts',
                    role: (session?.roles || [])[0] || 'User',
                    consentProfileAndLogin: privTier1,
                    consentPreferencesAndAiHistory: privTier2,
                  });
                  setPrivacyOpen(false);
                  flash(true, 'Đã lưu xác nhận đồng thuận dữ liệu cá nhân theo NĐ 13/2023.');
                } catch (err) {
                  setPrivErr(err.message);
                } finally {
                  setPrivSaving(false);
                }
              }}
            >
              {privSaving ? 'Đang lưu...' : 'Lưu đồng thuận'}
            </button>
          </div>
        </div>
      </div>
    )}

    <VinaCopilotDrawer
      apiBase=""
      botName="PartsCopilot"
      roleLabel={(session?.roles && session.roles.join(', ')) || 'Thủ kho PT · Mua hàng OEM · Cố vấn DV'}
      providerLabel="Gemini 3.5 Flash · Hybrid AI"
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
