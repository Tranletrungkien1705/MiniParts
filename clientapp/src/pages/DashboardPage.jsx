import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, downloadExport, fmtDT, fmtMoney, fmtNum } from '../api';
import { SvgBarChart, SvgDonutChart, StatusBadge } from '../components/UiComponents';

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

  return (
    <>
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
