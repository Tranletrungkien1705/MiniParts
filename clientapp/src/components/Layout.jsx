import React, { useEffect, useMemo, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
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
  Package,
  PackageCheck,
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
} from 'lucide-react';
import { Modal, RowDetailHost } from './UiComponents';
import { VinaLanguageSwitcher, VinaNotifBell } from '../vinacore-ui/index.js';
import { VinaSkyTopbar } from '../vinacore-ui/components/VinaSkyTopbar.jsx';
import { PartsChrome } from './partsMotion.jsx';

const IC = { size: 17, strokeWidth: 1.85, 'aria-hidden': true };

export const NAV_GROUPS = [
  {
    key: 'tier1-plan',
    icon: ShoppingCart,
    label: 'Mua hàng & Tái đặt',
    items: [
      { path: '/', icon: LayoutDashboard, label: 'Bảng điều hành Kho phụ tùng', group: 'Mua hàng & Tái đặt' },
      { path: '/operations/reorder', icon: RefreshCw, label: 'Tái đặt hàng theo định mức tồn', group: 'Mua hàng & Tái đặt' },
      { path: '/operations/purchase-orders', icon: ClipboardList, label: 'Đề xuất & Đơn mua hàng nhà cung cấp', group: 'Mua hàng & Tái đặt' },
      { path: '/master/suppliers', icon: Factory, label: 'Nhà cung cấp & Hãng sản xuất', group: 'Mua hàng & Tái đặt' },
    ],
  },
  {
    key: 'tier2-warehouse',
    icon: Warehouse,
    label: 'Kho kệ & Cấp xưởng',
    items: [
      { path: '/operations/grn', icon: PackageCheck, label: 'Phiếu nhập kho · Kiểm tra chất lượng · Cất hàng lên kệ', group: 'Kho kệ & Cấp xưởng' },
      { path: '/master/fitment', icon: Car, label: 'Dòng xe tương thích & Mã phụ tùng thay thế', group: 'Kho kệ & Cấp xưởng' },
      { path: '/operations/workshop', icon: Wrench, label: 'Lĩnh phụ tùng theo Phiếu sửa chữa xưởng', group: 'Kho kệ & Cấp xưởng' },
      { path: '/operations/transfers', icon: ArrowLeftRight, label: 'Điều chuyển kho & Xuất kho nội bộ', group: 'Kho kệ & Cấp xưởng' },
      { path: '/operations/cycle-counts', icon: ClipboardCheck, label: 'Kiểm kê mù · Khóa kệ & Chênh lệch tồn thực tế', group: 'Kho kệ & Cấp xưởng' },
      { path: '/operations/movements', icon: History, label: 'Thẻ kho & Nhật ký Nhập-Xuất-Tồn', group: 'Kho kệ & Cấp xưởng' },
    ],
  },
  {
    key: 'tier3-finance',
    icon: BarChart3,
    label: 'Bán sỉ & Báo cáo',
    items: [
      { path: '/operations/b2b-orders', icon: Building2, label: 'Đơn bán sỉ đại lý, Hóa đơn điện tử & Phiếu trả hàng', group: 'Bán sỉ & Báo cáo' },
      { path: '/operations/core-returns', icon: RotateCcw, label: 'Thu hồi xác phụ tùng cũ', group: 'Bán sỉ & Báo cáo' },
      { path: '/reports/nxt-tt200', icon: FileSpreadsheet, label: 'Nhập-Xuất-Tồn tổng hợp', group: 'Bán sỉ & Báo cáo' },
      { path: '/reports/valuation-abc', icon: PieChart, label: 'Định giá tồn kho & Phân loại nhóm hàng', group: 'Bán sỉ & Báo cáo' },
      { path: '/reports/aging', icon: Clock, label: 'Tuổi tồn kho & Hàng chậm luân chuyển (trên 90 ngày)', group: 'Bán sỉ & Báo cáo' },
      { path: '/reports/stockout', icon: TrendingUp, label: 'Tỷ lệ đáp ứng, Vòng quay & Thiếu hàng', group: 'Bán sỉ & Báo cáo' },
      { path: '/reports/b2b-ar', icon: ReceiptText, label: 'Doanh thu & Công nợ phải thu đại lý', group: 'Bán sỉ & Báo cáo' },
      { path: '/reports/vendor-workshop', icon: Award, label: 'Hiệu suất giao hàng nhà cung cấp & Hao hụt', group: 'Bán sỉ & Báo cáo' },
    ],
  },
  {
    key: 'tier4-master',
    icon: Database,
    label: 'Danh mục & Bảng giá',
    items: [
      { path: '/master/parts', icon: Package, label: 'Danh mục phụ tùng chính hãng', group: 'Danh mục & Bảng giá' },
      { path: '/master/warehouses', icon: MapPin, label: 'Kho hàng & Sơ đồ vị trí kệ', group: 'Danh mục & Bảng giá' },
      { path: '/master/bin-lots', icon: Layers, label: 'Tồn kho theo kệ & lô hàng', group: 'Danh mục & Bảng giá' },
      { path: '/master/dealers', icon: Store, label: 'Đại lý bán sỉ & Hạn mức tín dụng', group: 'Danh mục & Bảng giá' },
      { path: '/master/price-lists', icon: Tags, label: 'Bảng giá & Chiết khấu bán sỉ đại lý', group: 'Danh mục & Bảng giá' },
      { path: '/master/categories', icon: FolderTree, label: 'Nhóm phụ tùng & Thuế giá trị gia tăng', group: 'Danh mục & Bảng giá' },
      { path: '/master/config', icon: SlidersHorizontal, label: 'Đơn vị tính, Lý do chứng từ & Đơn vị vận chuyển', group: 'Danh mục & Bảng giá' },
    ],
  },
  {
    key: 'tier5-pppt',
    icon: Briefcase,
    label: 'Phân phối & Kế toán',
    items: [
      { path: '/pppt/pricing-requests', icon: BadgeDollarSign, label: 'Đổi giá, Đề nghị giá 2 cấp & Đồng bộ giá', group: 'Phân phối & Kế toán' },
      { path: '/pppt/warehouse-shipping', icon: Truck, label: 'Yêu cầu xuất kho, Phiếu vận chuyển & Khiếu nại thừa/thiếu/hư hỏng', group: 'Phân phối & Kế toán' },
      { path: '/pppt/purchase-invoices', icon: FileCheck2, label: 'Hóa đơn mua hàng & Đối khớp 3 bên', group: 'Phân phối & Kế toán' },
      { path: '/pppt/quotations-ar', icon: FileText, label: 'Báo giá bán sỉ, Công nợ phải thu đại lý & Giảm trừ công nợ', group: 'Phân phối & Kế toán' },
      { path: '/pppt/accounting-bo', icon: BookLock, label: 'Khóa kỳ, Bút toán sổ cái & Hàng đặt thiếu chờ bổ sung', group: 'Phân phối & Kế toán' },
      { path: '/pppt/masters-security', icon: ShieldCheck, label: 'Phân quyền kho, Chữ ký số & Hóa đơn điện tử', group: 'Phân phối & Kế toán' },
      { path: '/approval-matrix', icon: ShieldCheck, label: 'Ma trận Duyệt đa cấp', group: 'Phân phối & Kế toán' },
      { path: '/audit-trail', icon: History, label: 'Nhật ký Kiểm toán & Diff cấp trường', group: 'Phân phối & Kế toán' },
    ],
  },
  {
    key: 'tier6-p2',
    icon: Globe2,
    label: 'Nhập khẩu & Chất lượng',
    items: [
      { path: '/p2/import-logistics', icon: Ship, label: 'Lô nhập khẩu, Thông báo giao hàng trước & Phân bổ chi phí nhập khẩu', group: 'Nhập khẩu & Chất lượng' },
      { path: '/p2/warehouse-kits', icon: Boxes, label: 'Cất hàng lên kệ, Phiếu lấy hàng gộp, Bộ phụ tùng & Số khung xe', group: 'Nhập khẩu & Chất lượng' },
      { path: '/p2/quality-recall', icon: AlertTriangle, label: 'Khiếu nại chất lượng, Thu hồi phụ tùng lỗi & Hóa đơn điện tử', group: 'Nhập khẩu & Chất lượng' },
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
  const [cmdOpen, setCmdOpen] = useState(false);
  const [cmdQuery, setCmdQuery] = useState('');
  const [sessionModalOpen, setSessionModalOpen] = useState(false);
  const [exportBusy, setExportBusy] = useState('');
  const [apiKeyInput, setApiKeyInput] = useState(localStorage.getItem('miniparts_apikey') || 'demo-parts');

  const currentItem = ALL_ITEMS.find((it) => it.path === location.pathname)
    || (location.pathname === '/replenishment' ? ALL_ITEMS.find((it) => it.path === '/operations/reorder') : null)
    || (location.pathname === '/cycle-counts' ? ALL_ITEMS.find((it) => it.path === '/operations/cycle-counts') : null)
    || (location.pathname.startsWith('/pppt/price-') ? ALL_ITEMS.find((it) => it.path === '/pppt/pricing-requests') : null)
    || (location.pathname.startsWith('/pppt/stock-out') || location.pathname.startsWith('/pppt/shipping-notes') ? ALL_ITEMS.find((it) => it.path === '/pppt/warehouse-shipping') : null)
    || (location.pathname.startsWith('/pppt/purchase-invoices') ? ALL_ITEMS.find((it) => it.path === '/pppt/purchase-invoices') : null)
    || (location.pathname.startsWith('/pppt/quotations') || location.pathname.startsWith('/pppt/sales-invoices') ? ALL_ITEMS.find((it) => it.path === '/pppt/quotations-ar') : null)
    || (location.pathname.startsWith('/p2/import-logistics') ? ALL_ITEMS.find((it) => it.path === '/p2/import-logistics') : null)
    || (location.pathname.startsWith('/p2/recalls') || location.pathname.startsWith('/p2/e-invoices') ? ALL_ITEMS.find((it) => it.path === '/p2/quality-recall') : null)
    || ALL_ITEMS[0];

  const skyGroups = useMemo(
    () =>
      NAV_GROUPS.map((g) => ({
        id: g.key,
        label: g.label,
        items: g.items.map((it) => ({
          id: it.path,
          label: it.label,
          to: it.path,
          end: it.path === '/',
          active: currentItem.path === it.path,
        })),
      })),
    [currentItem.path]
  );

  useEffect(() => {
    const onKey = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setCmdQuery('');
        setCmdOpen(true);
      } else if (e.key === 'Escape') {
        setCmdOpen(false);
        setSessionModalOpen(false);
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

  const rightSlot = (
    <>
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
        aria-label={session?.authenticated ? "Tài khoản và tổ chức" : "Đăng nhập MiniSSO"}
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
    </>
  );

  return (
    <PartsChrome>
      <VinaSkyTopbar
        brandName="MiniParts"
        brandMark="MP"
        brandIcon={<Package size={16} strokeWidth={2} aria-hidden="true" />}
        onBrandClick={() => navigate('/')}
        groups={skyGroups}
        activePath={location.pathname}
        onNavigate={(item) => {
          if (item?.to) navigate(item.to);
        }}
        showAppSwitcher={true}
        rightSlot={rightSlot}
      />

      <main className="vsky-main">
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
                  window.dispatchEvent(new Event('miniparts:warehouse-credential-changed'));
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
          <div className="row" style={{ marginBottom: 12 }}>
            <a href={ssoPortalUrl} target="_blank" rel="noreferrer" className="btn ghost xs" style={{ textDecoration: 'none' }}>
              <ExternalLink size={13} aria-hidden="true" /> Cổng ứng dụng
            </a>
            <a href="/swagger" target="_blank" rel="noreferrer" className="btn ghost xs" style={{ textDecoration: 'none' }}>
              <BookOpen size={13} aria-hidden="true" /> Tài liệu kỹ thuật
            </a>
          </div>
          <div>
            <label>Mã kết nối kho mặc định</label>
            <input value={apiKeyInput} onChange={(e) => setApiKeyInput(e.target.value)} />
          </div>
        </Modal>
      )}
    </PartsChrome>
  );
}
