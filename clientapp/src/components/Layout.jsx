import React, { useEffect, useState } from 'react';
import { NavLink, useLocation, useNavigate } from 'react-router-dom';
import { Modal } from './UiComponents';

export const NAV_GROUPS = [
  {
    key: 'tier1-plan',
    label: '1. Đề xuất & Mua hàng (PR/PO)',
    items: [
      { path: '/', label: 'Bảng điều hành Kho PT', group: '1. Đề xuất & Mua hàng (PR/PO)' },
      { path: '/operations/reorder', label: 'Tái đặt hàng Min/Max & ROP', group: '1. Đề xuất & Mua hàng (PR/PO)' },
      { path: '/operations/purchase-orders', label: 'Đề xuất (PR) & Đơn mua NCC (PO)', group: '1. Đề xuất & Mua hàng (PR/PO)' },
      { path: '/master/suppliers', label: 'Nhà cung cấp & OEM', group: '1. Đề xuất & Mua hàng (PR/PO)' },
    ],
  },
  {
    key: 'tier2-warehouse',
    label: '2. Kho Bin, Thay thế & Cấp Xưởng',
    items: [
      { path: '/operations/grn', label: 'Nhận cổng GRN · IQC · Putaway', group: '2. Kho Bin, Thay thế & Cấp Xưởng' },
      { path: '/master/fitment', label: 'Dòng xe, Fitment & Mã thay thế', group: '2. Kho Bin, Thay thế & Cấp Xưởng' },
      { path: '/operations/workshop', label: 'Lĩnh phụ tùng Xưởng (RO)', group: '2. Kho Bin, Thay thế & Cấp Xưởng' },
      { path: '/operations/transfers', label: 'Điều chuyển Kho & PXK-KVCNB', group: '2. Kho Bin, Thay thế & Cấp Xưởng' },
      { path: '/operations/cycle-counts', label: 'Kiểm kê mù & Duyệt hao hụt', group: '2. Kho Bin, Thay thế & Cấp Xưởng' },
      { path: '/operations/movements', label: 'Thẻ kho & Nhật ký NXT', group: '2. Kho Bin, Thay thế & Cấp Xưởng' },
    ],
  },
  {
    key: 'tier3-finance',
    label: '3. B2B, Core/RMA & Báo cáo TT200',
    items: [
      { path: '/operations/b2b-orders', label: 'Đơn B2B, TT78 & Trả hàng (RMA)', group: '3. B2B, Core/RMA & Báo cáo TT200' },
      { path: '/operations/core-returns', label: 'Thu hồi Xác cũ (Core Return)', group: '3. B2B, Core/RMA & Báo cáo TT200' },
      { path: '/reports/nxt-tt200', label: 'NXT Tổng hợp (TT200 S10/S11)', group: '3. B2B, Core/RMA & Báo cáo TT200' },
      { path: '/reports/valuation-abc', label: 'Định giá & Ma trận ABC-XYZ', group: '3. B2B, Core/RMA & Báo cáo TT200' },
      { path: '/reports/aging', label: 'Tuổi tồn & Hàng chậm (>90d)', group: '3. B2B, Core/RMA & Báo cáo TT200' },
      { path: '/reports/stockout', label: 'Fill Rate, Turnover & Thiếu hàng', group: '3. B2B, Core/RMA & Báo cáo TT200' },
      { path: '/reports/b2b-ar', label: 'Doanh thu & Công nợ AR B2B', group: '3. B2B, Core/RMA & Báo cáo TT200' },
      { path: '/reports/vendor-workshop', label: 'Hiệu suất NCC OTIF & Core/Hao hụt', group: '3. B2B, Core/RMA & Báo cáo TT200' },
    ],
  },
  {
    key: 'tier4-master',
    label: '4. Danh mục Master & Giá B2B',
    items: [
      { path: '/master/parts', label: 'Danh mục Phụ tùng OEM', group: '4. Danh mục Master & Giá B2B' },
      { path: '/master/warehouses', label: 'Kho hàng & Sơ đồ Kệ Bin', group: '4. Danh mục Master & Giá B2B' },
      { path: '/master/bin-lots', label: 'Tồn Kho – Kệ Bin – Lô & Pin LFP', group: '4. Danh mục Master & Giá B2B' },
      { path: '/master/dealers', label: 'Đại lý B2B & Tín dụng', group: '4. Danh mục Master & Giá B2B' },
      { path: '/master/price-lists', label: 'Bảng giá & Chiết khấu B2B', group: '4. Danh mục Master & Giá B2B' },
      { path: '/master/categories', label: 'Nhóm phụ tùng & VAT', group: '4. Danh mục Master & Giá B2B' },
      { path: '/master/config', label: 'ĐVT, Lý do TT200 & Nhà xe', group: '4. Danh mục Master & Giá B2B' },
    ],
  },
  {
    key: 'tier5-pppt',
    label: '5. Nghiệp vụ PPPT & Kế toán Kho',
    items: [
      { path: '/pppt/pricing-requests', label: 'Đổi giá, YC Giá 2 cấp & Job DMS40', group: '5. Nghiệp vụ PPPT & Kế toán Kho' },
      { path: '/pppt/warehouse-shipping', label: 'YC Xuất kho, Phiếu VC & OS&D', group: '5. Nghiệp vụ PPPT & Kế toán Kho' },
      { path: '/pppt/purchase-invoices', label: 'Chứng từ HĐ Mua & Đối khớp 3 bên', group: '5. Nghiệp vụ PPPT & Kế toán Kho' },
      { path: '/pppt/quotations-ar', label: 'Báo giá B2B, Công nợ AR & Credit Note', group: '5. Nghiệp vụ PPPT & Kế toán Kho' },
      { path: '/pppt/accounting-bo', label: 'Khóa kỳ, Bút toán GL & Báo cáo BO/OTIF', group: '5. Nghiệp vụ PPPT & Kế toán Kho' },
      { path: '/pppt/masters-security', label: 'Phân quyền Kho, CKS & Cấu hình HĐĐT', group: '5. Nghiệp vụ PPPT & Kế toán Kho' },
    ],
  },
];

const ALL_ITEMS = NAV_GROUPS.flatMap((g) => g.items);

export function Layout({
  session,
  onStartSsoLogin,
  onLogout,
  flashMsg,
  clearFlash,
  flash,
  subbarActions,
  pageExport,
  children,
}) {
  const location = useLocation();
  const navigate = useNavigate();
  const [collapsed, setCollapsed] = useState(false);
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [navFilter, setNavFilter] = useState('');
  const [cmdOpen, setCmdOpen] = useState(false);
  const [cmdQuery, setCmdQuery] = useState('');
  const [sessionModalOpen, setSessionModalOpen] = useState(false);
  const [exportBusy, setExportBusy] = useState('');
  const [apiKeyInput, setApiKeyInput] = useState(localStorage.getItem('miniparts_apikey') || 'demo-parts');

  const currentItem = ALL_ITEMS.find((it) => it.path === location.pathname) || ALL_ITEMS[0];
  const activeGroupKey = NAV_GROUPS.find((g) => g.items.some((it) => it.path === location.pathname))?.key || NAV_GROUPS[0].key;
  const [openGroups, setOpenGroups] = useState(() => ({ [activeGroupKey]: true }));

  useEffect(() => {
    setMobileNavOpen(false);
    setOpenGroups((prev) => ({ ...prev, [activeGroupKey]: true }));
  }, [location.pathname, activeGroupKey]);

  const toggleGroup = (key) => {
    setOpenGroups((prev) => ({ ...prev, [key]: !prev[key] }));
  };

  useEffect(() => {
    const onKey = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setCmdQuery('');
        setCmdOpen(true);
      } else if (e.key === 'Escape') {
        setCmdOpen(false);
        setSessionModalOpen(false);
        setMobileNavOpen(false);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  async function handleScreenExport(kind) {
    if (exportBusy) return;
    const handler = kind === 'xlsx' ? pageExport?.onExportExcel : pageExport?.onExportPdf;
    if (!handler) {
      flash(false, `Màn hình "${currentItem.label}" đang tải dữ liệu để xuất ${kind.toUpperCase()}. Vui lòng thử lại sau giây lát.`);
      return;
    }
    setExportBusy(kind);
    try {
      await handler();
      flash(true, `Đã xuất ${kind === 'xlsx' ? 'Excel (.xlsx)' : 'PDF (.pdf)'} cho màn hình: ${pageExport?.title || currentItem.label}.`);
    } catch (e) {
      if (e?.message !== 'AUTH_REQUIRED') flash(false, e?.message || 'Xuất tệp thất bại.');
    } finally {
      setExportBusy('');
    }
  }

  const ssoPortalUrl = session?.ssoPortalUrl || 'https://minisso.onrender.com/portal';
  const ssoAuthority = session?.ssoAuthority || 'https://minisso.onrender.com';

  return (
    <div className="vc-shell">
      <header className="vc-topbar">
        <div className="vc-topbar-brand-wrap">
          <button
            type="button"
            className="vc-hamburger-btn mp-hamburger"
            aria-label="Mở menu điều hướng"
            onClick={() => setMobileNavOpen(true)}
          >
            ☰
          </button>
          <button
            type="button"
            className="vc-top-btn"
            style={{ padding: '6px 9px' }}
            title={collapsed ? 'Mở menu trái' : 'Thu gọn menu trái'}
            aria-label={collapsed ? 'Mở menu trái' : 'Thu gọn menu trái'}
            onClick={() => setCollapsed((c) => !c)}
          >
            {collapsed ? '☰' : '⇄'}
          </button>
          <NavLink to="/" className="vc-brand">
            <div className="vc-brand-mark">MP</div>
            <div>
              <div className="vc-brand-name">MiniParts</div>
              <div className="vc-brand-sub">Chuỗi cung ứng Phụ tùng OEM</div>
            </div>
          </NavLink>
        </div>

        <div className="vc-top-context" style={{ flex: 1, minWidth: 0, display: 'flex', alignItems: 'center', gap: 8, padding: '0 12px', overflow: 'hidden' }}>
          <span className="vc-top-crumb-group" style={{ fontSize: 12, color: 'rgba(255,255,255,0.72)', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
            {currentItem.group}
          </span>
          <span style={{ color: 'rgba(255,255,255,0.4)' }}>/</span>
          <strong style={{ fontSize: 13, color: '#fff', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
            {currentItem.label}
          </strong>
        </div>

        <div className="vc-top-right">
          <button
            type="button"
            className="vc-top-btn"
            onClick={() => {
              setCmdQuery('');
              setCmdOpen(true);
            }}
          >
            Tìm nhanh <span className="vc-kbd">Ctrl+K</span>
          </button>
          <button
            type="button"
            className="vc-top-btn"
            onClick={() => (session?.authenticated ? setSessionModalOpen(true) : onStartSsoLogin())}
          >
            {session?.authenticated
              ? `${session.tenant ? `[${session.tenant}] ` : ''}${session.name || session.email || 'Tài khoản'}`
              : 'Đăng nhập MiniSSO'}
          </button>
          {session?.authenticated && (
            <button type="button" className="vc-top-btn" onClick={onLogout}>
              Đăng xuất
            </button>
          )}
        </div>
      </header>

      <div className="vc-body">
        {mobileNavOpen && (
          <div
            className="mobile-nav-backdrop"
            aria-hidden="true"
            onClick={() => setMobileNavOpen(false)}
          />
        )}
        <aside className={`vc-sidebar ${collapsed ? 'collapsed' : ''} ${mobileNavOpen ? 'mobile-open' : ''}`}>
          <div className="vc-sidebar-head">
            <span className="vc-sidebar-title">Điều hướng Hệ thống</span>
            <button type="button" className="vc-collapse-btn" onClick={() => setCollapsed((c) => !c)} title="Thu gọn / Mở rộng">
              ⇄
            </button>
            <button
              type="button"
              className="vc-sidebar-close"
              aria-label="Đóng menu"
              onClick={() => setMobileNavOpen(false)}
            >
              ✕
            </button>
          </div>
          <div className="vc-sidebar-search">
            <input
              placeholder="Lọc màn hình..."
              value={navFilter}
              onChange={(e) => setNavFilter(e.target.value)}
            />
          </div>
          <div className="vc-subnav">
            {NAV_GROUPS.map((g) => {
              const q = navFilter.trim().toLowerCase();
              const filtered = g.items.filter((it) => !q || it.label.toLowerCase().includes(q));
              if (filtered.length === 0) return null;
              const isOpen = Boolean(q) || Boolean(openGroups[g.key]);
              return (
                <div key={g.key}>
                  <button
                    type="button"
                    className="vc-nav-group"
                    aria-expanded={isOpen}
                    onClick={() => toggleGroup(g.key)}
                  >
                    <span>{g.label}</span>
                    <span className="vc-nav-chev">{isOpen ? '▾' : '▸'}</span>
                  </button>
                  {isOpen && filtered.map((it) => (
                    <NavLink
                      key={it.path}
                      to={it.path}
                      end={it.path === '/'}
                      className={({ isActive }) => `vc-sublink ${isActive ? 'active' : ''}`}
                      onClick={() => setMobileNavOpen(false)}
                    >
                      <span>{it.label}</span>
                    </NavLink>
                  ))}
                </div>
              );
            })}
          </div>
          <div className="vc-sidebar-foot">
            <a href={ssoPortalUrl} target="_blank" rel="noreferrer" style={{ color: 'var(--brand)', fontWeight: 600, textDecoration: 'none' }}>
              ← Cổng 39 App
            </a>
            <a href="/swagger" target="_blank" rel="noreferrer" style={{ color: 'var(--brand)', fontWeight: 600, textDecoration: 'none' }}>
              API Docs
            </a>
          </div>
        </aside>

        <main className="vc-main">
          <div className="vc-subbar">
            <div className="breadcrumb">
              <span>{currentItem.group}</span>
              <span>/</span>
              <strong>{currentItem.label}</strong>
            </div>
            <div className="row">
              {pageExport?.onExportExcel && (
                <button
                  type="button"
                  className="btn ghost sm"
                  disabled={!!exportBusy}
                  onClick={() => handleScreenExport('xlsx')}
                  title={`Xuất Excel (.xlsx) · ${pageExport?.title || currentItem.label}`}
                >
                  {exportBusy === 'xlsx' ? 'Đang xuất...' : 'Xuất Excel (.xlsx)'}
                </button>
              )}
              {pageExport?.onExportPdf && (
                <button
                  type="button"
                  className="btn ghost sm"
                  disabled={!!exportBusy}
                  onClick={() => handleScreenExport('pdf')}
                  title={`In / Tải PDF · ${pageExport?.title || currentItem.label}`}
                >
                  {exportBusy === 'pdf' ? 'Đang tạo...' : 'In / Tải PDF'}
                </button>
              )}
              {subbarActions}
            </div>
          </div>

          <div className="content-body">
            {flashMsg && (
              <div className={`flash ${flashMsg.ok ? 'ok' : 'err'}`}>
                <span>{flashMsg.text}</span>
                <button type="button" className="btn xs gray" onClick={clearFlash}>
                  Đóng
                </button>
              </div>
            )}
            {children}
          </div>
        </main>
      </div>

      {cmdOpen && (
        <Modal title="Tìm nhanh phân hệ (Ctrl+K)" onClose={() => setCmdOpen(false)}>
          <input
            className="cmd-input"
            placeholder="Gõ tên màn hình (VD: PO, RO, Kho, Kiểm kê, ABC, Đại lý)..."
            value={cmdQuery}
            onChange={(e) => setCmdQuery(e.target.value)}
            autoFocus
          />
          <div className="cmd-list">
            {ALL_ITEMS.filter(
              (it) => !cmdQuery.trim() || `${it.label} ${it.group}`.toLowerCase().includes(cmdQuery.trim().toLowerCase())
            ).map((it) => (
              <button
                key={it.path}
                type="button"
                className="cmd-item"
                onClick={() => {
                  setCmdOpen(false);
                  navigate(it.path);
                }}
              >
                <span>
                  <b>{it.label}</b>
                </span>
                <span className="muted">{it.group}</span>
              </button>
            ))}
          </div>
        </Modal>
      )}

      {sessionModalOpen && (
        <Modal
          title="Tài khoản & Tổ chức (MiniSSO Tập trung)"
          small
          onClose={() => setSessionModalOpen(false)}
          footer={
            <>
              <button
                type="button"
                className="btn danger sm"
                onClick={() => {
                  setSessionModalOpen(false);
                  onLogout();
                }}
              >
                Đăng xuất SSO
              </button>
              <a
                href={`${ssoAuthority}/privacy-consent`}
                target="_blank"
                rel="noreferrer"
                className="btn ghost sm"
                style={{ textDecoration: 'none' }}
              >
                Quản trị tài khoản &amp; NĐ 13
              </a>
              <button
                type="button"
                className="btn sm"
                onClick={() => {
                  localStorage.setItem('miniparts_apikey', apiKeyInput.trim() || 'demo-parts');
                  setSessionModalOpen(false);
                  flash(true, 'Đã cập nhật API Key kho.');
                }}
              >
                Lưu cấu hình kho
              </button>
            </>
          }
        >
          <div className="dl">
            <div className="dl-item">
              <span className="k">Tổ chức (Tenant)</span>
              <span className="v"><b>{session?.tenant || 'VinaCore'}</b></span>
            </div>
            <div className="dl-item">
              <span className="k">Người dùng</span>
              <span className="v">{session?.name || '—'}</span>
            </div>
            <div className="dl-item">
              <span className="k">Email</span>
              <span className="v">{session?.email || '—'}</span>
            </div>
            <div className="dl-item">
              <span className="k">Vai trò</span>
              <span className="v mono">{(session?.roles || []).join(', ') || 'User'}</span>
            </div>
          </div>
          <div>
            <label>Mã Kho mặc định (API Key)</label>
            <input value={apiKeyInput} onChange={(e) => setApiKeyInput(e.target.value)} />
          </div>
        </Modal>
      )}
    </div>
  );
}
