import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, downloadExport, fmtDT, fmtMoney, fmtNum } from '../api';
import { SvgBarChart, SvgDonutChart, StatusBadge } from '../components/UiComponents';
import { VinaWorkflowMap } from '../vinacore-ui/index.js';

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
          Xuất Excel (.xlsx)
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() => downloadExport('/api/v1/export/parts.pdf', 'bang-gia-ton-kho-phu-tung.pdf').catch((e) => flash(false, e.message))}
        >
          In / Tải PDF
        </button>
        <button type="button" className="btn sm" onClick={() => navigate('/master/parts')}>
          + Quản lý Danh mục OEM
        </button>
        <button type="button" className="btn ghost sm" onClick={() => navigate('/operations/reorder')}>
          Cảnh báo ROP →
        </button>
      </>
    );
    load();
  }, []);

  if (loading && !stats) return <div className="card muted">Đang tải dữ liệu điều hành...</div>;
  if (!stats) return null;

  const slices = [
    { label: 'Đơn nháp (Draft)', value: stats.ordersDraft || 0, color: '#d97706' },
    { label: 'Đã xác nhận', value: stats.ordersConfirmed || 0, color: '#0284c7' },
    { label: 'Đã xuất giao', value: stats.ordersShipped || 0, color: '#059669' },
  ];

  const partsPipelineSteps = [
    {
      id: 'parts-b1',
      stepNo: 1,
      phase: 'input',
      title: 'Đề xuất Mua hàng (PR) & ROP',
      subtitle: 'Cảnh báo thiếu Min/Max, phân tích ABC-XYZ & khởi tạo đề xuất PR',
      role: 'Kho PT',
      count: stats.lowStockCount || 0,
      countLabel: 'dưới ROP',
      status: (stats.lowStockCount || 0) > 0 ? 'warn' : 'ok',
      route: '/operations/reorder',
    },
    {
      id: 'parts-b2',
      stepNo: 2,
      phase: 'input',
      title: 'Đặt hàng NCC (PO) & ASN',
      subtitle: 'Phát hành đơn mua PO gửi hãng/OEM và theo dõi thông báo giao ASN',
      role: 'Mua hàng',
      count: stats.poOpenCount || 0,
      countLabel: 'PO mở',
      status: (stats.poOpenCount || 0) > 0 ? 'warn' : 'ok',
      route: '/operations/purchase-orders',
    },
    {
      id: 'parts-b3',
      stepNo: 3,
      phase: 'process',
      title: 'IQC Kiểm định & Nhập kho GRN/Bin',
      subtitle: 'Kiểm định đầu vào IQC, nhập cổng GRN và cất kệ Bin/Lô/Pin LFP',
      role: 'Thủ kho',
      count: fmtNum(stats.totalUnits || 0),
      countLabel: 'tồn vật lý',
      status: 'ok',
      route: '/operations/grn',
    },
    {
      id: 'parts-b4',
      stepNo: 4,
      phase: 'process',
      title: 'Tra cứu Thay thế Mã (Supersession) & Giữ hàng',
      subtitle: 'Truy vết chuỗi mã OEM thay thế, Fitment dòng xe & giữ chỗ tồn',
      role: 'Cố vấn',
      count: fmtNum(stats.reservedUnits || 0),
      countLabel: 'đang giữ',
      status: 'ok',
      route: '/master/fitment',
    },
    {
      id: 'parts-b5',
      stepNo: 5,
      phase: 'approve',
      title: 'Xuất cấp Xưởng RO / Đơn B2B Đại lý',
      subtitle: 'Cấp phát phụ tùng lệnh sửa chữa RO, chuyển kho & giao đơn B2B',
      role: 'Kho PT',
      count: (stats.workshopOpenCount || 0) + (stats.ordersDraft || 0) + (stats.ordersConfirmed || 0),
      countLabel: 'phiếu chờ',
      status: ((stats.workshopOpenCount || 0) + (stats.ordersDraft || 0)) > 0 ? 'warn' : 'ok',
      route: '/operations/workshop',
    },
    {
      id: 'parts-b6',
      stepNo: 6,
      phase: 'finance',
      title: 'RMA Hoàn trả, Thu hồi Xác cũ & HĐĐT',
      subtitle: 'Thu hồi xác cũ Core Return, xử lý RMA hoàn trả & đối soát HĐĐT B2B',
      role: 'Kế toán',
      count: stats.ordersShipped || 0,
      countLabel: 'đơn xuất',
      status: 'ok',
      route: '/operations/core-returns',
    },
    {
      id: 'parts-b7',
      stepNo: 7,
      phase: 'done',
      title: 'Báo cáo NXT TT200 & Dead Stock',
      subtitle: 'Sổ tổng hợp NXT Thông tư 200 S10/S11, tuổi tồn chậm & giá vốn MAC',
      role: 'Quản lý',
      count: fmtNum(stats.totalSkus || 0),
      countLabel: 'SKU OEM',
      status: 'ok',
      route: '/reports/nxt-tt200',
    },
  ];

  return (
    <>
      <VinaWorkflowMap
        title="Quy trình Chuỗi cung ứng Phụ tùng OEM (7 Bước Đầu – Cuối)"
        subtitle="Theo dõi liền mạch từ Đề xuất ROP → PO NCC → GRN/IQC Kệ Bin → Thay thế mã → Xuất Xưởng RO / B2B → RMA & Core Return → Báo cáo NXT TT200."
        steps={partsPipelineSteps}
        activeStepId="parts-b1"
        onSelectStep={(step) => step?.route && navigate(step.route)}
      />

      <div className="kpi-grid">
        <div className="kpi" onClick={() => navigate('/master/parts')}>
          <div className="kpi-top">
            <span className="kpi-label">Tổng mã SKU OEM</span>
            <div className="kpi-icon">SKU</div>
          </div>
          <div className="kpi-val">{fmtNum(stats.totalSkus)}</div>
          <div className="kpi-sub">
            Tồn vật lý: {fmtNum(stats.totalUnits)} · Giữ chỗ: {fmtNum(stats.reservedUnits)}
          </div>
        </div>

        <div className="kpi" onClick={() => navigate('/reports/valuation-abc')}>
          <div className="kpi-top">
            <span className="kpi-label">Giá trị Vốn Tồn kho (MAC)</span>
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
            {stats.lowStockCount || 0} SKU
          </div>
          <div className="kpi-sub">Hết hàng: {stats.outOfStockCount || 0} · PO đang mở: {stats.poOpenCount || 0}</div>
        </div>

        <div className="kpi" onClick={() => navigate('/operations/workshop')}>
          <div className="kpi-top">
            <span className="kpi-label">Vận hành Xưởng &amp; Kho</span>
            <div className="kpi-icon">RO</div>
          </div>
          <div className="kpi-val">{stats.workshopOpenCount || 0} phiếu RO</div>
          <div className="kpi-sub">
            Đang đi đường: {stats.transfersInTransitCount || 0} · Kiểm kê: {stats.cycleCountsOpenCount || 0}
          </div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Số lượng tồn kho theo Nhóm phụ tùng</h3>
            <span className="muted">Đơn vị: cái / bộ / chai</span>
          </div>
          <SvgBarChart data={stats.byCategory || []} valueKey="qty" labelKey="category" formatVal={(v) => fmtNum(v)} />
        </div>

        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Tiến độ Đơn hàng Đại lý B2B</h3>
            <span className="muted">Tổng {stats.ordersTotal || 0} đơn</span>
          </div>
          <SvgDonutChart slices={slices} centerLabel="Đơn B2B" />
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h3 className="card-title">Biến động Thẻ kho gần nhất</h3>
          <span className="muted">Bấm vào dòng để xem chi tiết SKU &amp; Nhập/Xuất nhanh</span>
        </div>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Thời gian</th>
                <th>SKU</th>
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
                <tr key={m.id} className="clickable" onClick={() => onOpenPart(m.sku)}>
                  <td className="mono">{fmtDT(m.at)}</td>
                  <td className="mono">
                    <b>{m.sku}</b>
                  </td>
                  <td>{m.partName}</td>
                  <td>
                    <StatusBadge status={m.movementType} />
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
