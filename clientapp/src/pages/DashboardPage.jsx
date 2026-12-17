import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, downloadExport, fmtDT, fmtMoney, fmtNum } from '../api';
import { SvgBarChart, SvgDonutChart, rd } from '../components/UiComponents';
import { VinaWorkflowMap } from '../vinacore-ui/index.js';

const VI_MOVEMENT = {
  IN: ['Nhập kho (+)', 'success'],
  OUT: ['Xuất kho (-)', 'warning'],
  ADJUST: ['Điều chỉnh', 'primary'],
  ORDER_OUT: ['Xuất đơn bán sỉ đại lý', 'info'],
  ORDER_CANCEL: ['Hoàn kho hủy đơn', 'secondary'],
  PO_IN: ['Nhập từ đơn mua hàng (+)', 'success'],
  WORKSHOP_OUT: ['Xuất xưởng sửa chữa (-)', 'warning'],
  WORKSHOP_RETURN: ['Hoàn trả từ xưởng (+)', 'primary'],
  TRANSFER_OUT: ['Xuất điều chuyển (-)', 'info'],
  TRANSFER_IN: ['Nhận điều chuyển (+)', 'success'],
  CYCLE_ADJUST: ['Điều chỉnh kiểm kê', 'primary'],
  RMA_IN: ['Nhập hàng đại lý trả lại (+)', 'primary'],
};

function ViMovementBadge({ status }) {
  const [label, cls] = VI_MOVEMENT[status] || [status || '—', 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
}

export function DashboardPage({ setSubbarActions, onOpenPart, flash }) {
  const navigate = useNavigate();
  const [stats, setStats] = useState(null);
  const [moves, setMoves] = useState([]);
  const [loading, setLoading] = useState(true);

  async function load() {
    setLoading(true);
    try {
      const [st, mv] = await Promise.all([api('/api/stats'), api('/api/stock-card?take=12')]);
      setStats(st);
      setMoves(mv.items || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() => downloadExport('/api/v1/export/parts.xlsx', 'phu-tung-ton-kho.xlsx').catch((e) => flash(false, e.message))}
        >
          Xuất Excel tồn kho
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() => downloadExport('/api/v1/export/parts.pdf', 'bang-gia-ton-kho-phu-tung.pdf').catch((e) => flash(false, e.message))}
        >
          In PDF tồn kho
        </button>
        <button type="button" className="btn sm" onClick={() => navigate('/master/parts')}>
          + Quản lý danh mục phụ tùng
        </button>
        <button type="button" className="btn ghost sm" onClick={() => navigate('/operations/reorder')}>
          Cảnh báo điểm đặt hàng lại →
        </button>
      </>
    );
    load();
  }, []);

  if (loading && !stats) return <div className="card muted">Đang tải dữ liệu điều hành...</div>;
  if (!stats) return null;

  const slices = [
    { label: 'Đơn bản nháp', value: stats.ordersDraft || 0, color: '#d97706' },
    { label: 'Đã xác nhận', value: stats.ordersConfirmed || 0, color: '#0284c7' },
    { label: 'Đã xuất giao', value: stats.ordersShipped || 0, color: '#059669' },
  ];

  const partsPipelineSteps = [
    {
      id: 'parts-b1',
      stepNo: 1,
      phase: 'input',
      title: 'Đề xuất mua hàng & Điểm đặt hàng lại',
      subtitle: 'Cảnh báo thiếu định mức tồn tối thiểu, phân loại ABC-XYZ & khởi tạo đề xuất mua',
      role: 'Kho PT',
      count: stats.lowStockCount || 0,
      countLabel: 'dưới điểm đặt lại',
      status: (stats.lowStockCount || 0) > 0 ? 'warn' : 'ok',
      route: '/operations/reorder',
    },
    {
      id: 'parts-b2',
      stepNo: 2,
      phase: 'input',
      title: 'Đơn mua hàng nhà cung cấp',
      subtitle: 'Phát hành đơn mua hàng gửi hãng/nhà cung cấp và theo dõi thông báo giao hàng trước',
      role: 'Mua hàng',
      count: stats.poOpenCount || 0,
      countLabel: 'đơn mua mở',
      status: (stats.poOpenCount || 0) > 0 ? 'warn' : 'ok',
      route: '/operations/purchase-orders',
    },
    {
      id: 'parts-b3',
      stepNo: 3,
      phase: 'process',
      title: 'Kiểm tra chất lượng đầu vào & Cất hàng lên kệ',
      subtitle: 'Kiểm định đầu vào, lập phiếu nhập kho và cất hàng lên kệ theo lô & pin bảo dưỡng',
      role: 'Thủ kho',
      count: fmtNum(stats.totalUnits || 0),
      countLabel: 'tồn vật lý',
      status: 'ok',
      route: '/operations/grn',
      passLabel: 'Bước 4 · Tra cứu & Giữ tồn',
      passRoute: '/master/fitment',
      failLabel: 'Chất lượng / Thu hồi NCC',
      failRoute: '/p2/quality-recall',
    },
    {
      id: 'parts-b4',
      stepNo: 4,
      phase: 'process',
      title: 'Tra cứu mã phụ tùng thay thế & Giữ tồn',
      subtitle: 'Truy vết chuỗi mã phụ tùng thay thế, tương thích theo dòng xe & giữ chỗ tồn kho',
      role: 'Cố vấn',
      count: fmtNum(stats.reservedUnits || 0),
      countLabel: 'đang giữ tồn',
      status: 'ok',
      route: '/master/fitment',
    },
    {
      id: 'parts-b5',
      stepNo: 5,
      phase: 'approve',
      title: 'Xuất xưởng sửa chữa & Bán sỉ đại lý',
      subtitle: 'Cấp phát phụ tùng cho phiếu sửa chữa xưởng, điều chuyển liên kho & giao đơn đại lý',
      role: 'Kho PT',
      count: (stats.workshopOpenCount || 0) + (stats.ordersDraft || 0) + (stats.ordersConfirmed || 0),
      countLabel: 'phiếu chờ xử lý',
      status: ((stats.workshopOpenCount || 0) + (stats.ordersDraft || 0)) > 0 ? 'warn' : 'ok',
      route: '/operations/workshop',
      passLabel: 'Bước 6 · Thu hồi Core & HĐĐT',
      passRoute: '/operations/core-returns',
      failLabel: 'Điều chuyển / Kiểm kê Kho',
      failRoute: '/operations/transfers',
    },
    {
      id: 'parts-b6',
      stepNo: 6,
      phase: 'finance',
      title: 'Trả hàng đại lý, Thu hồi xác cũ & HĐĐT',
      subtitle: 'Thu hồi xác phụ tùng cũ bảo hành, xử lý phiếu trả hàng & đối soát hóa đơn điện tử',
      role: 'Kế toán',
      count: stats.ordersShipped || 0,
      countLabel: 'đơn đã xuất',
      status: 'ok',
      route: '/operations/core-returns',
      passLabel: 'Bước 7 · Báo cáo NXT TT200',
      passRoute: '/reports/nxt-tt200',
      failLabel: 'Cảnh báo Tồn & Chậm luân chuyển',
      failRoute: '/reports/aging',
    },
    {
      id: 'parts-b7',
      stepNo: 7,
      phase: 'done',
      title: 'Báo cáo Nhập - Xuất - Tồn & Hàng tồn chậm',
      subtitle: 'Sổ tổng hợp Nhập - Xuất - Tồn Thông tư 200, hàng tồn chậm / tồn chết & giá vốn bình quân',
      role: 'Quản lý',
      count: fmtNum(stats.totalSkus || 0),
      countLabel: 'mã phụ tùng',
      status: 'ok',
      route: '/reports/nxt-tt200',
    },
  ];

  return (
    <>
      <VinaWorkflowMap
        title="Quy trình chuỗi cung ứng phụ tùng chính hãng (7 bước đầu – cuối)"
        subtitle="Theo dõi liền mạch từ Điểm đặt hàng lại → Đơn mua hàng → Kiểm tra chất lượng đầu vào & Cất kệ → Mã thay thế → Xuất xưởng & Bán sỉ đại lý → Trả hàng & Thu hồi xác cũ → Báo cáo Nhập - Xuất - Tồn."
        steps={partsPipelineSteps}
        activeStepId="parts-b1"
        onSelectStep={(step) => step?.route && navigate(step.route)}
      />

      <div className="kpi-grid">
        <div className="kpi" onClick={() => navigate('/master/parts')}>
          <div className="kpi-top">
            <span className="kpi-label">Tổng mã phụ tùng chính hãng</span>
            <div className="kpi-icon">PT</div>
          </div>
          <div className="kpi-val">{fmtNum(stats.totalSkus)}</div>
          <div className="kpi-sub">
            Tồn vật lý: {fmtNum(stats.totalUnits)} · Giữ chỗ: {fmtNum(stats.reservedUnits)}
          </div>
        </div>

        <div className="kpi" onClick={() => navigate('/reports/valuation-abc')}>
          <div className="kpi-top">
            <span className="kpi-label">Giá trị vốn tồn kho (Bình quân)</span>
            <div className="kpi-icon">₫</div>
          </div>
          <div className="kpi-val" style={{ color: 'var(--ok)' }}>
            {fmtMoney(stats.inventoryCostValue)}
          </div>
          <div className="kpi-sub">Giá trị bán lẻ: {fmtMoney(stats.inventoryValue)}</div>
        </div>

        <div className="kpi" onClick={() => navigate('/operations/reorder')}>
          <div className="kpi-top">
            <span className="kpi-label">Cảnh báo đặt hàng lại</span>
            <div className="kpi-icon">!</div>
          </div>
          <div className="kpi-val" style={{ color: 'var(--err)' }}>
            {stats.lowStockCount || 0} mã phụ tùng
          </div>
          <div className="kpi-sub">Hết hàng: {stats.outOfStockCount || 0} · Đơn mua đang mở: {stats.poOpenCount || 0}</div>
        </div>

        <div className="kpi" onClick={() => navigate('/operations/workshop')}>
          <div className="kpi-top">
            <span className="kpi-label">Vận hành xưởng &amp; kho</span>
            <div className="kpi-icon">XS</div>
          </div>
          <div className="kpi-val">{stats.workshopOpenCount || 0} phiếu xưởng</div>
          <div className="kpi-sub">
            Đang điều chuyển: {stats.transfersInTransitCount || 0} · Kiểm kê mở: {stats.cycleCountsOpenCount || 0}
          </div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Số lượng tồn kho theo nhóm phụ tùng</h3>
            <span className="muted">Đơn vị: cái / bộ / chai</span>
          </div>
          <SvgBarChart data={stats.byCategory || []} valueKey="qty" labelKey="category" formatVal={(v) => fmtNum(v)} />
        </div>

        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Tiến độ đơn hàng bán sỉ đại lý</h3>
            <span className="muted">Tổng {stats.ordersTotal || 0} đơn</span>
          </div>
          <SvgDonutChart slices={slices} centerLabel="Đơn đại lý" />
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h3 className="card-title">Biến động thẻ kho gần nhất</h3>
          <span className="muted">Nhấp đúp vào dòng để xem chi tiết mã phụ tùng &amp; nhập/xuất nhanh</span>
        </div>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Thời gian</th>
                <th>Mã phụ tùng</th>
                <th>Tên phụ tùng</th>
                <th>Loại giao dịch</th>
                <th className="right">Số lượng</th>
                <th className="right">Tồn sau</th>
                <th>Kho</th>
                <th>Chứng từ</th>
              </tr>
            </thead>
            <tbody>
              {moves.map((m) => (
                <tr key={m.id} {...rd(m, () => onOpenPart(m.sku))}>
                  <td className="mono">{fmtDT(m.at)}</td>
                  <td className="mono">
                    <b>{m.sku}</b>
                  </td>
                  <td>{m.partName}</td>
                  <td>
                    <ViMovementBadge status={m.movementType} />
                  </td>
                  <td className="right tnum">
                    <b>{m.qty > 0 ? `+${m.qty}` : m.qty}</b>
                  </td>
                  <td className="right tnum">{m.balanceAfter}</td>
                  <td className="mono">{m.warehouseCode}</td>
                  <td className="mono">{m.refNo || '—'}</td>
                </tr>
              ))}
              {moves.length === 0 && (
                <tr>
                  <td colSpan={8} className="muted">
                    Chưa có biến động thẻ kho.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>
    </>
  );
}
