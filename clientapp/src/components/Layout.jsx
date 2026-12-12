import React, { useEffect, useState } from 'react';
import { NavLink, useLocation, useNavigate } from 'react-router-dom';
import {
  AlertTriangle,
  ArrowLeftRight,
  Award,
  BadgeDollarSign,
  BarChart3,
  BookLock,
  BookOpen,
  Boxes,
  Briefcase,
  Building2,
  Car,
  ChevronDown,
  ChevronRight,
  ClipboardCheck,
  ClipboardList,
  Clock,
  Database,
  ExternalLink,
  Factory,
  FileCheck2,
  FileSpreadsheet,
  FileText,
  FolderTree,
  Globe2,
  History,
  Layers,
  LayoutDashboard,
  LogIn,
  LogOut,
  MapPin,
  Menu,
  Package,
  PackageCheck,
  PanelLeftClose,
  PanelLeftOpen,
  PieChart,
  ReceiptText,
  RefreshCw,
  RotateCcw,
  Search,
  ShieldCheck,
  Ship,
  ShoppingCart,
  SlidersHorizontal,
  Store,
  Tags,
  TrendingUp,
  Truck,
  User,
  Warehouse,
  Wrench,
  X,
} from 'lucide-react';
import { Modal, RowDetailHost } from './UiComponents';
import { VinaAppSwitcherButton, VinaLanguageSwitcher, VinaNotifBell } from '../vinacore-ui/index.js';

const IC = { size: 18, strokeWidth: 1.85, 'aria-hidden': true };

export const NAV_GROUPS = [
  {
    key: 'tier1-plan',
    icon: ShoppingCart,
    label: '1. Đề xuất & Đơn mua hàng',
    items: [
      { path: '/', icon: LayoutDashboard, label: 'Bảng điều hành Kho phụ tùng', group: '1. Đề xuất & Đơn mua hàng' },
      { path: '/operations/reorder', icon: RefreshCw, label: 'Tái đặt hàng theo định mức tồn', group: '1. Đề xuất & Đơn mua hàng' },
      { path: '/operations/purchase-orders', icon: ClipboardList, label: 'Đề xuất & Đơn mua hàng nhà cung cấp', group: '1. Đề xuất & Đơn mua hàng' },
      { path: '/master/suppliers', icon: Factory, label: 'Nhà cung cấp & Hãng sản xuất', group: '1. Đề xuất & Đơn mua hàng' },
    ],
  },
  {
    key: 'tier2-warehouse',
    icon: Warehouse,
    label: '2. Kho kệ, Mã thay thế & Cấp xưởng',
    items: [
      { path: '/operations/grn', icon: PackageCheck, label: 'Phiếu nhập kho · Kiểm tra chất lượng · Cất hàng lên kệ', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/master/fitment', icon: Car, label: 'Dòng xe tương thích & Mã phụ tùng thay thế', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/operations/workshop', icon: Wrench, label: 'Lĩnh phụ tùng theo Phiếu sửa chữa xưởng', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/operations/transfers', icon: ArrowLeftRight, label: 'Điều chuyển kho & Xuất kho nội bộ', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/operations/cycle-counts', icon: ClipboardCheck, label: 'Kiểm kê mù · Khóa kệ & Chênh lệch tồn thực tế', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
      { path: '/operations/movements', icon: History, label: 'Thẻ kho & Nhật ký Nhập-Xuất-Tồn', group: '2. Kho kệ, Mã thay thế & Cấp xưởng' },
    ],
  },
  {
    key: 'tier3-finance',
    icon: BarChart3,
    label: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán',
    items: [
      { path: '/operations/b2b-orders', icon: Building2, label: 'Đơn bán sỉ đại lý, Hóa đơn điện tử & Phiếu trả hàng', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/operations/core-returns', icon: RotateCcw, label: 'Thu hồi xác phụ tùng cũ', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/nxt-tt200', icon: FileSpreadsheet, label: 'Nhập-Xuất-Tồn tổng hợp', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/valuation-abc', icon: PieChart, label: 'Định giá tồn kho & Phân loại nhóm hàng', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/aging', icon: Clock, label: 'Tuổi tồn kho & Hàng chậm luân chuyển (trên 90 ngày)', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/stockout', icon: TrendingUp, label: 'Tỷ lệ đáp ứng, Vòng quay & Thiếu hàng', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/b2b-ar', icon: ReceiptText, label: 'Doanh thu & Công nợ phải thu đại lý', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
      { path: '/reports/vendor-workshop', icon: Award, label: 'Hiệu suất giao hàng nhà cung cấp & Hao hụt', group: '3. Bán sỉ đại lý, Xác cũ & Báo cáo kế toán' },
    ],
  },
  {
    key: 'tier4-master',
    icon: Database,
    label: '4. Danh mục chuẩn & Bảng giá bán sỉ',
    items: [
      { path: '/master/parts', icon: Package, label: 'Danh mục phụ tùng chính hãng', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/warehouses', icon: MapPin, label: 'Kho hàng & Sơ đồ vị trí kệ', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/bin-lots', icon: Layers, label: 'Tồn kho theo kệ & lô hàng', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/dealers', icon: Store, label: 'Đại lý bán sỉ & Hạn mức tín dụng', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/price-lists', icon: Tags, label: 'Bảng giá & Chiết khấu bán sỉ đại lý', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/categories', icon: FolderTree, label: 'Nhóm phụ tùng & Thuế giá trị gia tăng', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
      { path: '/master/config', icon: SlidersHorizontal, label: 'Đơn vị tính, Lý do chứng từ & Đơn vị vận chuyển', group: '4. Danh mục chuẩn & Bảng giá bán sỉ' },
    ],
  },
  {
    key: 'tier5-pppt',
    icon: Briefcase,
    label: '5. Nghiệp vụ phân phối & Kế toán kho',
    items: [
      { path: '/pppt/pricing-requests', icon: BadgeDollarSign, label: 'Đổi giá, Đề nghị giá 2 cấp & Đồng bộ giá', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/warehouse-shipping', icon: Truck, label: 'Yêu cầu xuất kho, Phiếu vận chuyển & Khiếu nại thừa/thiếu/hư hỏng', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/purchase-invoices', icon: FileCheck2, label: 'Hóa đơn mua hàng & Đối khớp 3 bên', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/quotations-ar', icon: FileText, label: 'Báo giá bán sỉ, Công nợ phải thu đại lý & Giảm trừ công nợ', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/accounting-bo', icon: BookLock, label: 'Khóa kỳ, Bút toán sổ cái & Hàng đặt thiếu chờ bổ sung', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
      { path: '/pppt/masters-security', icon: ShieldCheck, label: 'Phân quyền kho, Chữ ký số & Hóa đơn điện tử', group: '5. Nghiệp vụ phân phối & Kế toán kho' },
    ],
  },
  {
    key: 'tier6-p2',
    icon: Globe2,
    label: '6. Nhập khẩu, Kho thông minh & Chất lượng',
    items: [
      { path: '/p2/import-logistics', icon: Ship, label: 'Lô nhập khẩu, Thông báo giao hàng trước & Phân bổ chi phí nhập khẩu', group: '6. Nhập khẩu, Kho thông minh & Chất lượng' },
      { path: '/p2/warehouse-kits', icon: Boxes, label: 'Cất hàng lên kệ, Phiếu lấy hàng gộp, Bộ phụ tùng & Số khung xe', group: '6. Nhập khẩu, Kho thông minh & Chất lượng' },
      { path: '/p2/quality-recall', icon: AlertTriangle, label: 'Khiếu nại chất lượng, Thu hồi phụ tùng lỗi & Hóa đơn điện tử', group: '6. Nhập khẩu, Kho thông minh & Chất lượng' },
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

  const currentItem = ALL_ITEMS.find((it) => it.path === location.pathname)
    || (location.pathname.startsWith('/pppt/price-') ? ALL_ITEMS.find((it) => it.path === '/pppt/pricing-requests') : null)
    || (location.pathname.startsWith('/pppt/stock-out') || location.pathname.startsWith('/pppt/shipping-notes') ? ALL_ITEMS.find((it) => it.path === '/pppt/warehouse-shipping') : null)
    || (location.pathname.startsWith('/pppt/purchase-invoices') ? ALL_ITEMS.find((it) => it.path === '/pppt/purchase-invoices') : null)
    || (location.pathname.startsWith('/pppt/quotations') || location.pathname.startsWith('/pppt/sales-invoices') ? ALL_ITEMS.find((it) => it.path === '/pppt/quotations-ar') : null)
    || (location.pathname.startsWith('/p2/import-logistics') ? ALL_ITEMS.find((it) => it.path === '/p2/import-logistics') : null)
    || (location.pathname.startsWith('/p2/recalls') || location.pathname.startsWith('/p2/e-invoices') ? ALL_ITEMS.find((it) => it.path === '/p2/quality-recall') : null)
    || ALL_ITEMS[0];
  const [openGroups, setOpenGroups] = useState({}); // mặc định đóng hết các nhóm

  useEffect(() => {
    setMobileNavOpen(false);
  }, [location.pathname]);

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

  const ssoPortalUrl = session?.ssoPortalUrl || '#';
  const ssoAuthority = session?.ssoAuthority || '';

  return (
    <div className="vc-shell">
      {mobileNavOpen && (
        <div
          className="mobile-nav-backdrop"
          aria-hidden="true"
          onClick={() => setMobileNavOpen(false)}
        />
      )}

      <aside className={`vc-sidebar${collapsed ? ' collapsed' : ''}${mobileNavOpen ? ' mobile-open' : ''}`} aria-label="Điều hướng MiniParts">
        <div className="vc-sidebar-head">
          <NavLink to="/" className="vc-brand" onClick={() => setMobileNavOpen(false)}>
            <div className="vc-brand-mark"><Package {...IC} /></div>
            <div style={{ minWidth: 0 }}>
              <div className="vc-brand-name">MiniParts</div>
              <div className="vc-brand-sub">Chuỗi cung ứng Phụ tùng</div>
            </div>
          </NavLink>
          <button
            type="button"
            className="vc-sidebar-close"
            aria-label="Đóng menu"
            onClick={() => setMobileNavOpen(false)}
          >
            <X {...IC} />
          </button>
        </div>

        <div className="vc-sidebar-search">
          <Search size={15} strokeWidth={1.85} className="vc-sidebar-search-ico" aria-hidden="true" />
          <input
            type="text"
            placeholder="Lọc nhanh menu..."
            aria-label="Lọc nhanh menu..."
            value={navFilter}
            onChange={(e) => setNavFilter(e.target.value)}
          />
        </div>

        <nav className="vc-subnav">
          {NAV_GROUPS.map((g) => {
            const q = navFilter.trim().toLowerCase();
            const filtered = g.items.filter((it) => !q || it.label.toLowerCase().includes(q));
            if (filtered.length === 0) return null;
            const isOpen = Boolean(q) || Boolean(openGroups[g.key]);
            const GroupIcon = g.icon;
            return (
              <div key={g.key} className="vc-nav-section">
                <button
                  type="button"
                  className={`vc-nav-group${isOpen ? ' is-open' : ''}`}
                  aria-expanded={isOpen}
                  onClick={() => toggleGroup(g.key)}
                >
                  <span className="vc-nav-group-label">
                    <span className="vc-nav-ico" aria-hidden="true"><GroupIcon {...IC} /></span>
                    <span>{g.label}</span>
                  </span>
                  <span className="vc-nav-chev" aria-hidden="true">
                    {isOpen ? <ChevronDown size={16} strokeWidth={1.85} /> : <ChevronRight size={16} strokeWidth={1.85} />}
                  </span>
                </button>
                {isOpen && filtered.map((it) => {
                  const ItemIcon = it.icon;
                  return (
                    <NavLink
                      key={it.path}
                      to={it.path}
                      end={it.path === '/'}
                      className={({ isActive }) => `vc-sublink${isActive ? ' active' : ''}`}
                      onClick={() => setMobileNavOpen(false)}
                    >
                      <span className="vc-nav-ico" aria-hidden="true"><ItemIcon {...IC} /></span>
                      <span className="vc-sublink-text">{it.label}</span>
                    </NavLink>
                  );
                })}
              </div>
            );
          })}
        </nav>

        <div className="vc-sidebar-foot">
          <a href={ssoPortalUrl} target="_blank" rel="noreferrer" className="vc-foot-link">
            <ExternalLink size={14} strokeWidth={1.85} aria-hidden="true" />
            <span>Cổng ứng dụng</span>
          </a>
          <a href="/swagger" target="_blank" rel="noreferrer" className="vc-foot-link">
            <BookOpen size={14} strokeWidth={1.85} aria-hidden="true" />
            <span>Tài liệu kỹ thuật</span>
          </a>
        </div>
      </aside>

      <div className="vc-main-wrap">
        <header className="vc-topbar">
          <div className="vc-topbar-left">
            <button
              type="button"
              className="vc-hamburger-btn"
              aria-label="Mở menu điều hướng"
              aria-expanded={mobileNavOpen}
              onClick={() => setMobileNavOpen((v) => !v)}
            >
              <Menu {...IC} />
            </button>
            <button
              type="button"
              className="vc-sidebar-toggle-btn"
              title={collapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
              aria-label={collapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
              onClick={() => setCollapsed((c) => !c)}
            >
              {collapsed ? <PanelLeftOpen {...IC} /> : <PanelLeftClose {...IC} />}
            </button>
            <VinaAppSwitcherButton />
            <div className="vc-topbar-crumb">
              <span className="vc-top-crumb-group">{currentItem.group}</span>
              <span className="vc-top-crumb-sep">/</span>
              <strong className="vc-top-crumb-cur">{currentItem.label}</strong>
            </div>
          </div>

          <div className="vc-topbar-actions">
            <button
              type="button"
              className="vc-tb-btn vc-tb-search"
              title="Tìm nhanh màn hình (Ctrl+K)"
              aria-label="Tìm nhanh màn hình"
              onClick={() => {
                setCmdQuery('');
                setCmdOpen(true);
              }}
            >
              <Search {...IC} />
              <span className="vc-tb-label">Tìm nhanh</span>
              <span className="vc-kbd">Ctrl+K</span>
            </button>
            <VinaNotifBell />
            <VinaLanguageSwitcher />
            <button
              type="button"
              className="vc-tb-btn vc-tb-user"
              onClick={() => (session?.authenticated ? setSessionModalOpen(true) : onStartSsoLogin())}
              title={session?.authenticated ? (session.email || session.name || 'Tài khoản') : 'Đăng nhập MiniSSO'}
            >
              {session?.authenticated ? <User {...IC} /> : <LogIn {...IC} />}
              <span className="vc-tb-user-name">
                {session?.authenticated
                  ? `${session.tenant ? `[${session.tenant}] ` : ''}${session.name || session.email || 'Tài khoản'}`
                  : 'Đăng nhập MiniSSO'}
              </span>
            </button>
            {session?.authenticated && (
              <button
                type="button"
                className="vc-tb-btn vc-tb-logout"
                onClick={onLogout}
                title="Đăng xuất"
                aria-label="Đăng xuất"
              >
                <LogOut {...IC} />
                <span className="vc-tb-label">Đăng xuất</span>
              </button>
            )}
          </div>
        </header>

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
                  <FileSpreadsheet size={15} strokeWidth={1.85} aria-hidden="true" />
                  <span>{exportBusy === 'xlsx' ? 'Đang xuất...' : 'Xuất Excel (.xlsx)'}</span>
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
                  <FileText size={15} strokeWidth={1.85} aria-hidden="true" />
                  <span>{exportBusy === 'pdf' ? 'Đang tạo...' : 'In / Tải PDF'}</span>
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

      <RowDetailHost />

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
            ).map((it) => {
              const ItemIcon = it.icon;
              return (
                <button
                  key={it.path}
                  type="button"
                  className="cmd-item"
                  onClick={() => {
                    setCmdOpen(false);
                    navigate(it.path);
                  }}
                >
                  <span style={{ display: 'inline-flex', alignItems: 'center', gap: 8 }}>
                    <ItemIcon size={16} strokeWidth={1.85} aria-hidden="true" />
                    <b>{it.label}</b>
                  </span>
                  <span className="muted">{it.group}</span>
                </button>
              );
            })}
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
            {session?.tenant && (
              <div className="dl-item">
                <span className="k">Đại lý / Đơn vị</span>
                <span className="v"><b>{session.tenant}</b></span>
              </div>
            )}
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
            <label>Mã kết nối kho mặc định</label>
            <input value={apiKeyInput} onChange={(e) => setApiKeyInput(e.target.value)} />
          </div>
        </Modal>
      )}
    </div>
  );
}
