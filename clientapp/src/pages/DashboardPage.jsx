/**
 * DashboardPage.jsx: tường bánh răng. Mỗi bánh là một nhóm phụ tùng, to theo số tồn; bánh có đèn đỏ là nhóm còn mã dưới định mức.
 */
import React, { useEffect, useMemo } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, downloadExport, fmtDT, fmtMoney, fmtNum } from '../api';
import { rd } from '../components/UiComponents';
import { VinaWorkflowMap } from '../vinacore-ui/index.js';
import { VinaScene } from '../scene/VinaScene.jsx';
import { Part, useSources } from './useSources.jsx';
import '@fontsource-variable/archivo/wght.css';
import './dashboard.css';

const SOURCES = {
  stats: () => api('/api/stats'),
  parts: () => api('/api/parts?pageSize=500'),
  alerts: () => api('/api/parts/reorder-alerts'),
  moves: () => api('/api/stock-card?take=8'),
};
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


export function DashboardPage({ setSubbarActions, onOpenPart, flash }) {
  const navigate = useNavigate();
  const { data, part } = useSources(SOURCES);
  const stats = data.stats || {};
  const parts = data.parts?.items || [];
  const alerts = data.alerts?.items || [];
  const moves = data.moves?.items || [];

  useEffect(() => {
    const save = (url, name) => downloadExport(url, name).catch((e) => flash(false, e.message));
    setSubbarActions(
      <>
        <button type="button" className="btn ghost sm" onClick={() => save('/api/v1/export/parts.xlsx', 'phu-tung-ton-kho.xlsx')}>Xuất Excel tồn kho</button>
        <button type="button" className="btn ghost sm" onClick={() => save('/api/v1/export/parts.pdf', 'bang-gia-ton-kho-phu-tung.pdf')}>In PDF tồn kho</button>
      </>
    );
  }, []); // eslint-disable-line react-hooks/exhaustive-deps

  const groups = useMemo(() => {
    const m = new Map();
    parts.forEach((p) => { const g = m.get(p.category) || { name: p.category, qty: 0, low: 0, skus: 0 }; g.qty += p.stockQty; g.skus += 1; if (p.lowStock) g.low += 1; m.set(p.category, g); });
    return [...m.values()].sort((a, b) => b.qty - a.qty).slice(0, 8);
  }, [data.parts]); // eslint-disable-line react-hooks/exhaustive-deps
  const low = useMemo(() => alerts.filter((a) => a.stockQty <= a.minStock).sort((a, b) => a.stockQty / Math.max(1, a.minStock) - b.stockQty / Math.max(1, b.minStock)), [data.alerts]); // eslint-disable-line react-hooks/exhaustive-deps

  const todos = [
    [(stats.ordersDraft || 0) + (stats.ordersConfirmed || 0), 'đơn đại lý chờ giao', '/operations/b2b-orders'],
    [stats.workshopOpenCount, 'phiếu xưởng chờ phụ tùng', '/operations/workshop'],
    [stats.poOpenCount, 'đơn mua chưa về đủ', '/operations/purchase-orders'],
    [stats.transfersInTransitCount, 'chuyến điều chuyển trên đường', '/operations/transfers'],
    [stats.cycleCountsOpenCount, 'phiên kiểm kê đang mở', '/operations/cycle-counts'],
  ].filter(([n]) => n > 0);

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
    <div className="gw" data-dash="tap-chi">
      <h1 className="gw-title">
        {data.stats ? <><b>{fmtNum(stats.lowStockCount)}</b> <span>mã phụ tùng<br />dưới định mức</span></> : <Part of={part('stats')} height={170} />}
      </h1>

      <div className="gw-grid">
        <section className="gw-wall">
          <VinaScene className="gw-scene" load={() => import('../scene/gearwall.js')} data={data.parts && groups} label="Tồn theo nhóm phụ tùng"
            items={groups.map((g) => ({ label: g.name, note: `${fmtNum(g.qty)} tồn, ${g.skus} mã${g.low ? `, ${g.low} mã thiếu` : ''}` }))} onPick={() => navigate('/master/parts')} />
          {part('parts').failed && <Part of={part('parts')} />}
        </section>
        <nav className="gw-todo" aria-label="Việc cần làm">
          <h2>Đang chờ</h2>
          <Part of={part('stats')} height={260}>
            {todos.length === 0 ? <p>Không còn việc chờ.</p> : todos.map(([n, label, to]) => <button type="button" key={to} onClick={() => navigate(to)}><b>{fmtNum(n)}</b>{label}</button>)}
          </Part>
        </nav>
        <Part of={part('stats')} height={90}>
          <p className="gw-worth">Kho đang giữ <strong>{fmtMoney(stats.inventoryCostValue)}</strong> giá vốn trong {fmtNum(stats.totalUnits)} đơn vị hàng, {fmtNum(stats.reservedUnits)} đã giữ chỗ.</p>
        </Part>
      </div>

      <section className="gw-need">
        <header><h2>Đặt thêm mã nào</h2><button type="button" onClick={() => navigate('/operations/reorder')}>Lập đề xuất mua</button></header>
        <Part of={part('alerts')} height={300}>
          {low.length === 0 ? <p>Mọi mã đều trên định mức.</p> : (
            <ul>{low.slice(0, 6).map((p) => (
              <li key={p.sku} onClick={() => onOpenPart(p.sku)}>
                <strong>{p.name}</strong><small>{p.sku}, kệ {p.locationBin || 'chưa xếp'}</small>
                <i style={{ '--w': `${Math.min(100, (p.stockQty / Math.max(1, p.maxStock)) * 100)}%`, '--min': `${Math.min(100, (p.minStock / Math.max(1, p.maxStock)) * 100)}%` }} />
                <span>còn <b>{fmtNum(p.stockQty)}</b> / {fmtNum(p.minStock)} {p.unit}</span>
                <span>{p.onOrderQty > 0 ? `đang về ${fmtNum(p.onOrderQty)}` : `nên đặt ${fmtNum(p.suggestedOrderQty)}`}</span>
              </li>
            ))}</ul>
          )}
        </Part>
      </section>

      <section className="gw-moves">
        <header><h2>Thẻ kho vừa ghi</h2><button type="button" onClick={() => navigate('/operations/movements')}>Xem hết</button></header>
        <Part of={part('moves')} height={320}>
          {moves.length === 0 ? <p>Chưa có biến động thẻ kho.</p> : (
            <table><tbody>{moves.map((m) => (
              <tr key={m.id} {...rd(m, () => onOpenPart(m.sku))}>
                <td className={`q ${m.qty > 0 ? 'in' : 'out'}`}>{m.qty > 0 ? `+${fmtNum(m.qty)}` : fmtNum(m.qty)}</td>
                <td><strong>{m.partName}</strong><small>{m.sku}</small></td>
                <td>{(VI_MOVEMENT[m.movementType] || [m.movementType])[0].replace(/ \([+-]\)/, '')}<small>{m.refNo || 'không có chứng từ'}</small></td>
                <td className="r">tồn {fmtNum(m.balanceAfter)}<small>{fmtDT(m.at)}</small></td>
              </tr>
            ))}</tbody></table>
          )}
        </Part>
      </section>

      <VinaWorkflowMap title="Đường đi của phụ tùng" subtitle="" steps={data.stats ? partsPipelineSteps : partsPipelineSteps.map((s) => ({ ...s, count: '…' }))} activeStepId="parts-b1" onSelectStep={(step) => step?.route && navigate(step.route)} />
    </div>
  );
}
