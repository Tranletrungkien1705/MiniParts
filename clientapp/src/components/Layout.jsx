import React, { useEffect, useState } from 'react';
import { NavLink, useLocation, useNavigate } from 'react-router-dom';
import { Modal } from './UiComponents';

export const NAV_GROUPS = [
  {
    key: 'tier1-plan',
    label: '1. Đề xuất & Đơn mua hàng',
    items: [
      { path: '/', label: 'Bảng điều hành Kho phụ tùng', group: '1. Đề xuất & Đơn mua hàng' },
      { path: '/operations/reorder', label: 'Tái đặt hàng theo định mức tồn', group: '1. Đề xuất & Đơn mua hàng' },
      { path: '/operations/purchase-orders', label: 'Đề xuất & Đơn mua hàng nhà cung cấp', group: '1. Đề xuất & Đơn mua hàng' },
      { path: '/master/suppliers', label: 'Nhà cung cấp & Hãng sản xuất', group: '1. Đề xuất & Đơn mua hàng' },
    ],
  },
  {
    key: 'tier2-warehouse',
    label: '2. Kho kệ, Mã thay thế & Cấp xưởng',
    items: [
      { path: '/operations/grn', label: 'Phiếu nhập kho · Kiểm tra chất lượng · Cất hàng lên kệ', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/master/fitment', label: 'Dòng xe tương thích & Mã phụ tùng thay thế', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/operations/workshop', label: 'Lĩnh phụ tùng theo Phiếu sửa chữa xưởng', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/operations/transfers', label: 'Điều chuyển kho & Xuất kho nội bộ', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/operations/cycle-counts', label: 'Kiểm kê mù · Khóa kệ & Chênh lệch tồn thực tế', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/operations/movements', label: 'Thẻ kho & Nhật ký Nhập-Xuất-Tồn', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
    ],
  },
  {
    key: 'tier3-finance',
    label: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán',
    items: [
      { path: '/operations/b2b-orders', label: 'Đơn bán sỉ đại lý, Hóa đơn điện tử (TT78) & Phiếu trả hàng', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/operations/core-returns', label: 'Thu hồi xác phụ tùng cũ', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/nxt-tt200', label: 'Nhập-Xuất-Tồn tổng hợp (Sổ S10/S11)', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/valuation-abc', label: 'Định giá tồn kho & Phân loại nhóm hàng', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/aging', label: 'Tuổi tồn kho & Hàng chậm luân chuyển (>90 ngày)', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/stockout', label: 'Tỷ lệ đáp ứng, Vòng quay & Thiếu hàng', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/b2b-ar', label: 'Doanh thu & Công nợ phải thu đại lý', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/vendor-workshop', label: 'Hiệu suất giao hàng nhà cung cấp & Hao hụt', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
    ],
  },
  {
    key: 'tier4-master',
    label: '4. Danh mục chuẩn & Bảng giá bán sỉ',
    items: [
      { path: '/master/parts', label: 'Danh mục phụ tùng chính hãng', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/warehouses', label: 'Kho hàng & Sơ đồ vị trí kệ', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/bin-lots', label: 'Tồn kho theo kệ, lô & Pin lưu trữ', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/dealers', label: 'Đại lý bán sỉ & Hạn mức tín dụng', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/price-lists', label: 'Bảng giá & Chiết khấu bán sỉ đại lý', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/categories', label: 'Nhóm phụ tùng & Thuế giá trị gia tăng', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/config', label: 'Đơn vị tính, Lý do chứng từ & Đơn vị vận chuyển', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
    ],
  },
  {
    key: 'tier5-pppt',
    label: '5. Nghiệp vụ phân phối & Kế toán kho',
    items: [
      { path: '/pppt/pricing-requests', label: 'Đổi giá, Đề nghị giá 2 cấp & Đồng bộ giá', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/warehouse-shipping', label: 'Yêu cầu xuất kho, Phiếu vận chuyển & Khiếu nại thừa/thiếu/hư hỏng', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/purchase-invoices', label: 'Hóa đơn mua hàng & Đối khớp 3 bên', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/quotations-ar', label: 'Báo giá bán sỉ, Công nợ phải thu đại lý & Giảm trừ công nợ', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/accounting-bo', label: 'Khóa kỳ, Bút toán sổ cái & Hàng đặt thiếu chờ bổ sung', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/masters-security', label: 'Phân quyền kho, Chữ ký số & Hóa đơn điện tử', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
    ],
  },
  {
    key: 'tier6-p2',
    label: '6. Nhập khẩu, Kho thông minh & Chất lượng',
    items: [
      { path: '/p2/import-logistics', label: 'Lô nhập khẩu, Thông báo giao hàng trước & Phân bổ chi phí nhập khẩu', group: '6. Nhập khẩu, Kho thông minh & Chất lượng' },
      { path: '/p2/warehouse-kits', label: 'Cất hàng lên kệ, Phiếu lấy hàng gộp, Bộ phụ tùng & Số khung xe', group: '6. Nhập khẩu, Kho thông minh & Chất lượng' },
      { path: '/p2/quality-recall', label: 'Khiếu nại chất lượng, Thu hồi phụ tùng lỗi & Hóa đơn điện tử (TT78)', group: '6. Nhập khẩu, Kho thông minh & Chất lượng' },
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
              <div className="vc-brand-sub">Chuỗi cung ứng Phụ tùng chính hãng</div>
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
              Tài liệu API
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
            placeholder="Gõ tên màn hình (VD: Đơn mua hàng, Kho, Kiểm kê, Đại lý, Nhập khẩu)..."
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
          title="Tài khoản & Tổ chức (Đăng nhập tập trung)"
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
                Đăng xuất tài khoản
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
                  flash(true, 'Đã cập nhật khóa kết nối kho.');
                }}
              >
                Lưu cấu hình kho
              </button>
            </>
          }
        >
          <div className="dl">
            <div className="dl-item">
              <span className="k">Tổ chức</span>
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
              <span className="v mono">{(session?.roles || []).join(', ') || 'Người dùng'}</span>
            </div>
          </div>
          <div>
            <label>Khóa kết nối kho mặc định</label>
            <input value={apiKeyInput} onChange={(e) => setApiKeyInput(e.target.value)} />
          </div>
        </Modal>
      )}
    </div>
  );
}
