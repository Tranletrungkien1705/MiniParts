import React, { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { api, downloadTableExport, fmtDate, fmtMoney, fmtNum, viStatus } from '../api';
import { StatusBadge, rd } from '../components/UiComponents';
import { openVinaPdfPreview } from '../vinacore-ui/components/VinaTopbarHub.jsx';

function PageHeader({ title, subtitle }) {
  return (
    <div className="page-head" style={{ marginBottom: 14 }}>
      <h2 style={{ margin: '0 0 4px', fontSize: 19, fontWeight: 800 }}>{title}</h2>
      {subtitle && <p className="muted" style={{ margin: 0, fontSize: 13 }}>{subtitle}</p>}
    </div>
  );
}

function Tabs({ value, onChange, items }) {
  return (
    <div className="tabs" style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 14 }}>
      {items.map((it) => (
        <button
          key={it.value}
          type="button"
          className={`btn sm ${value === it.value ? '' : 'ghost'}`}
          onClick={() => onChange(it.value)}
        >
          {it.label}
        </button>
      ))}
    </div>
  );
}

function EmptyState({ text }) {
  return <div className="muted" style={{ padding: 20, textAlign: 'center' }}>{text}</div>;
}

function DataTable({ columns, rows, empty, onRowDoubleClick, noRowDetail = false }) {
  if (!rows || rows.length === 0) return empty || <EmptyState text="Chưa có dữ liệu." />;
  return (
    <div className="table-wrap" style={{ overflowX: 'auto' }} data-no-row-detail={noRowDetail || onRowDoubleClick ? 'true' : undefined}>
      <table>
        <thead>
          <tr>
            {columns.map((c) => <th key={c.key}>{c.label}</th>)}
          </tr>
        </thead>
        <tbody>
          {rows.map((r, idx) => (
            <tr
              key={r.shipment?.id || r.id || r.shipmentCode || r.shipmentNo || r.asnNo || r.waveNo || r.kitCode || r.claimCode || r.claimNo || r.recallCode || r.recallNo || r.invoiceNo || idx}
              {...(onRowDoubleClick
                ? {
                    className: 'clickable',
                    style: { cursor: 'pointer' },
                    title: 'Nhấp đúp để mở trang chi tiết chứng từ',
                    onDoubleClick: (e) => {
                      if (e.target.closest('button, a, input, select')) return;
                      onRowDoubleClick(r);
                    },
                  }
                : rd(r))}
            >
              {columns.map((c) => <td key={c.key}>{c.render ? c.render(r) : (r[c.key] ?? '—')}</td>)}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

async function safeGetList(url) {
  try {
    const res = await api.get(url);
    if (Array.isArray(res)) return res;
    return res?.items || res?.data || [];
  } catch {
    return [];
  }
}

// =========================================================================
// 1. LÔ NHẬP KHẨU, THÔNG BÁO GIAO HÀNG TRƯỚC (ASN) & PHÂN BỔ CHI PHÍ NHẬP KHẨU
// =========================================================================
export function ImportLogisticsPage({ setSubbarActions, flash }) {
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const tab = searchParams.get('tab') || 'shipments';
  const setTab = (next) => setSearchParams({ tab: next }, { replace: true });
  const [shipments, setShipments] = useState([]);
  const [asns, setAsns] = useState([]);
  const [landedCosts, setLandedCosts] = useState([]);
  const [busy, setBusy] = useState(false);

  const normalizeShip = (raw) => {
    const s = raw?.shipment || raw || {};
    const lines = raw?.lines || [];
    return {
      ...s,
      lines,
      shipmentCode: s.shipmentCode || s.shipmentNo || `#${s.id}`,
      totalQty: lines.reduce((a, b) => a + Number(b.expectedQty || b.qty || 0), 0),
      totalOverhead: Number(s.freightCost || 0) + Number(s.insuranceCost || 0) + Number(s.importDutyCost || 0) + Number(s.portHandlingCost || 0),
    };
  };

  const load = useCallback(async () => {
    const [s, a, c] = await Promise.all([
      safeGetList('/api/p2/import-shipments'),
      safeGetList('/api/p2/asns'),
      safeGetList('/api/p2/landed-costs'),
    ]);
    setShipments(s.map(normalizeShip));
    setAsns(a.map(normalizeShip));
    setLandedCosts(c.map(normalizeShip));
  }, []);

  useEffect(() => { load(); }, [load]);

  useEffect(() => {
    setSubbarActions?.(
      <>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'shipments'
            ? shipments.map(r => [r.shipmentCode, r.billOfLadingNo || '—', r.containerNo || '—', r.vesselOrFlight || '—', fmtDate(r.etaDate), r.totalLandedCost || 0, viStatus(r.status)])
            : tab === 'asn'
              ? asns.map(r => [r.shipmentCode, r.billOfLadingNo || '—', fmtDate(r.etaDate), fmtNum(r.totalQty), viStatus(r.status)])
              : landedCosts.map(r => [r.shipmentCode, r.totalFobValue || 0, r.totalOverhead || 0, r.totalLandedCost || 0, r.landedCostAllocated ? 'Đã phân bổ' : 'Chờ phân bổ']);
          const cols = tab === 'shipments'
            ? ['Mã lô nhập', 'Số vận đơn', 'Số container', 'Tàu / Chuyến bay', 'Dự kiến cập cảng', 'Tổng Landed Cost', 'Trạng thái']
            : tab === 'asn'
              ? ['Số thông báo (ASN)', 'Số vận đơn', 'Ngày dự kiến', 'Tổng số lượng', 'Trạng thái']
              : ['Mã lô nhập khẩu', 'Giá trị FOB', 'Chi phí nhập khẩu', 'Tổng Landed Cost', 'Phân bổ giá vốn'];
          return downloadTableExport('xlsx', `Nhập khẩu & Chi phí (${tab})`, cols, rows);
        }}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'shipments'
            ? shipments.map(r => [r.shipmentCode, r.billOfLadingNo || '—', r.containerNo || '—', fmtDate(r.etaDate), viStatus(r.status)])
            : tab === 'asn'
              ? asns.map(r => [r.shipmentCode, r.billOfLadingNo || '—', fmtDate(r.etaDate), fmtNum(r.totalQty), viStatus(r.status)])
              : landedCosts.map(r => [r.shipmentCode, fmtMoney(r.totalFobValue), fmtMoney(r.totalOverhead), fmtMoney(r.totalLandedCost), r.landedCostAllocated ? 'Đã phân bổ' : 'Chờ']);
          const cols = tab === 'shipments'
            ? ['Mã lô nhập', 'Số vận đơn', 'Container', 'Dự kiến cập cảng', 'Trạng thái']
            : tab === 'asn'
              ? ['Số thông báo', 'Vận đơn', 'Ngày dự kiến', 'Số lượng', 'Trạng thái']
              : ['Mã lô nhập', 'FOB', 'Chi phí NK', 'Tổng Landed', 'Phân bổ'];
          return downloadTableExport('pdf', `Nhập khẩu & Chi phí (${tab})`, cols, rows);
        }}>In / Tải PDF</button>
      </>
    );
  }, [tab, shipments, asns, landedCosts, setSubbarActions]);

  async function advanceShipment(item, nextStatus) {
    setBusy(true);
    try {
      const key = item.id ?? item.shipmentCode;
      await api.post(`/api/p2/import-shipments/${encodeURIComponent(key)}/status`, { status: nextStatus });
      flash?.(true, `Đã cập nhật lô ${item.shipmentCode} sang trạng thái: ${viStatus(nextStatus)}.`);
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function receiveAsn(item) {
    setBusy(true);
    try {
      const key = item.id ?? item.shipmentCode;
      await api.post(`/api/p2/asns/${encodeURIComponent(key)}/receive`, {});
      flash?.(true, `Đã xác nhận nhận hàng theo thông báo ${item.shipmentCode}.`);
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function allocateLandedCost(item) {
    setBusy(true);
    try {
      const key = item.id ?? item.shipmentCode;
      await api.post(`/api/p2/landed-costs/${encodeURIComponent(key)}/allocate`, {});
      flash?.(true, 'Đã phân bổ chi phí nhập khẩu vào giá vốn bình quân.');
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div>
      <PageHeader
        title="Lô nhập khẩu, Thông báo giao hàng trước & Phân bổ chi phí nhập khẩu"
        subtitle="Theo dõi vận đơn, số container, tiến độ thông quan, lịch giao hàng trước tại cổng kho và phân bổ chi phí vào giá vốn"
      />
      <Tabs
        value={tab}
        onChange={setTab}
        items={[
          { value: 'shipments', label: `Lô nhập khẩu & Vận đơn (${shipments.length})` },
          { value: 'asn', label: `Thông báo giao hàng trước (${asns.length})` },
          { value: 'landed', label: `Phân bổ chi phí nhập khẩu (${landedCosts.length})` },
        ]}
      />

      {tab === 'shipments' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h3 className="card-title">Danh sách Lô nhập khẩu & Container / Vận đơn</h3>
              <div className="muted">Nhấp đúp dòng hoặc bấm Xem chi tiết để mở không gian quản trị đa dòng & phân bổ Landed Cost.</div>
            </div>
            <button type="button" className="btn" onClick={() => navigate('/p2/import-logistics/new')}>+ Tạo chứng từ mới</button>
          </div>
          <DataTable
            noRowDetail
            onRowDoubleClick={(r) => navigate(`/p2/import-logistics/${encodeURIComponent(r.shipmentCode)}`)}
            columns={[
              { key: 'shipmentCode', label: 'Mã lô nhập', render: r => <Link to={`/p2/import-logistics/${encodeURIComponent(r.shipmentCode)}`} className="mono" style={{ color: 'var(--brand)', fontWeight: 700, textDecoration: 'none' }}>{r.shipmentCode}</Link> },
              { key: 'billOfLadingNo', label: 'Số vận đơn', render: r => r.billOfLadingNo || '—' },
              { key: 'containerNo', label: 'Số container', render: r => r.containerNo || '—' },
              { key: 'lines', label: 'Số dòng SKU', render: r => r.lines?.length ?? 0 },
              { key: 'etaDate', label: 'Dự kiến cập cảng', render: r => fmtDate(r.etaDate) },
              { key: 'totalLandedCost', label: 'Tổng Landed Cost', render: r => fmtMoney(r.totalLandedCost || r.totalFobValue) },
              { key: 'status', label: 'Trạng thái', render: r => <StatusBadge status={r.status} /> },
              {
                key: 'act',
                label: 'Thao tác',
                render: r => (
                  <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                    <button type="button" className="btn xs ghost" onClick={() => navigate(`/p2/import-logistics/${encodeURIComponent(r.shipmentCode)}`)}>Xem chi tiết</button>
                    {r.status === 'Planned' && <button type="button" className="btn xs ghost" disabled={busy} onClick={() => advanceShipment(r, 'InTransit')}>Đang vận chuyển</button>}
                    {r.status === 'InTransit' && <button type="button" className="btn xs ghost" disabled={busy} onClick={() => advanceShipment(r, 'Arrived')}>Đã cập cảng</button>}
                    {r.status === 'Arrived' && <button type="button" className="btn xs" disabled={busy} onClick={() => advanceShipment(r, 'CustomsCleared')}>Đã thông quan</button>}
                    {r.status === 'CustomsCleared' && <button type="button" className="btn xs" disabled={busy} onClick={() => advanceShipment(r, 'Received')}>Đã nhập kho</button>}
                  </div>
                ),
              },
            ]}
            rows={shipments}
            empty={<EmptyState text="Chưa có lô nhập khẩu nào." />}
          />
        </div>
      )}

      {tab === 'asn' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h3 className="card-title">Danh sách Thông báo giao hàng trước (ASN)</h3>
              <div className="muted">Khai báo đa dòng phụ tùng dự kiến về kho & xác nhận tiếp nhận tại cổng kho.</div>
            </div>
            <button type="button" className="btn" onClick={() => navigate('/p2/import-logistics/new')}>+ Tạo chứng từ mới</button>
          </div>
          <DataTable
            noRowDetail
            onRowDoubleClick={(r) => navigate(`/p2/import-logistics/${encodeURIComponent(r.shipmentCode)}`)}
            columns={[
              { key: 'shipmentCode', label: 'Số thông báo', render: r => <Link to={`/p2/import-logistics/${encodeURIComponent(r.shipmentCode)}`} className="mono" style={{ color: 'var(--brand)', fontWeight: 700, textDecoration: 'none' }}>{r.shipmentCode}</Link> },
              { key: 'billOfLadingNo', label: 'Số vận đơn', render: r => r.billOfLadingNo || '—' },
              { key: 'vesselOrFlight', label: 'Tàu / Chuyến bay', render: r => r.vesselOrFlight || '—' },
              { key: 'etaDate', label: 'Ngày giao dự kiến', render: r => fmtDate(r.etaDate) },
              { key: 'totalQty', label: 'Tổng SL dự kiến', render: r => fmtNum(r.totalQty) },
              { key: 'status', label: 'Trạng thái', render: r => <StatusBadge status={r.status} /> },
              {
                key: 'act',
                label: 'Thao tác',
                render: r => (
                  <div className="row" style={{ gap: 6 }}>
                    <button type="button" className="btn xs ghost" onClick={() => navigate(`/p2/import-logistics/${encodeURIComponent(r.shipmentCode)}`)}>Xem chi tiết</button>
                    {r.status !== 'Received' ? <button type="button" className="btn xs" disabled={busy} onClick={() => receiveAsn(r)}>Xác nhận nhận hàng</button> : <span className="muted">Đã tiếp nhận</span>}
                  </div>
                ),
              },
            ]}
            rows={asns}
            empty={<EmptyState text="Chưa có thông báo giao hàng trước nào." />}
          />
        </div>
      )}

      {tab === 'landed' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h3 className="card-title">Phân bổ chi phí nhập khẩu (Landed Cost) vào giá vốn</h3>
              <div className="muted">Mở chi tiết lô nhập để bổ sung cước tàu, bảo hiểm, thuế nhập khẩu và phân bổ tự động theo tỷ trọng FOB.</div>
            </div>
            <button type="button" className="btn" onClick={() => navigate('/p2/import-logistics/new')}>+ Tạo chứng từ mới</button>
          </div>
          <DataTable
            noRowDetail
            onRowDoubleClick={(r) => navigate(`/p2/import-logistics/${encodeURIComponent(r.shipmentCode)}`)}
            columns={[
              { key: 'shipmentCode', label: 'Mã lô nhập khẩu', render: r => <Link to={`/p2/import-logistics/${encodeURIComponent(r.shipmentCode)}`} className="mono" style={{ color: 'var(--brand)', fontWeight: 700, textDecoration: 'none' }}>{r.shipmentCode}</Link> },
              { key: 'totalFobValue', label: 'Giá trị FOB', render: r => fmtMoney(r.totalFobValue) },
              { key: 'totalOverhead', label: 'Tổng chi phí NK', render: r => fmtMoney(r.totalOverhead) },
              { key: 'totalLandedCost', label: 'Tổng Landed Cost', render: r => fmtMoney(r.totalLandedCost) },
              { key: 'landedCostAllocated', label: 'Trạng thái phân bổ', render: r => <StatusBadge status={r.landedCostAllocated ? 'Allocated' : 'Pending'} /> },
              {
                key: 'act',
                label: 'Hạch toán giá vốn',
                render: r => (
                  <div className="row" style={{ gap: 6 }}>
                    <button type="button" className="btn xs ghost" onClick={() => navigate(`/p2/import-logistics/${encodeURIComponent(r.shipmentCode)}`)}>Xem chi tiết</button>
                    {!r.landedCostAllocated ? <button type="button" className="btn xs" disabled={busy} onClick={() => allocateLandedCost(r)}>Phân bổ vào giá vốn</button> : <span className="muted">Đã phân bổ</span>}
                  </div>
                ),
              },
            ]}
            rows={landedCosts}
            empty={<EmptyState text="Chưa có khoản chi phí nhập khẩu nào." />}
          />
        </div>
      )}
    </div>
  );
}

// =========================================================================
// 2. KHO THÔNG MINH, BỘ PHỤ TÙNG ĐỊNH KỲ & TRA CỨU MÃ THAY THẾ / SỐ KHUNG XE
// =========================================================================
export function SmartWarehouseAndKitPage({ setSubbarActions, flash }) {
  const [tab, setTab] = useState('putaway-wave');
  const [putaways, setPutaways] = useState([]);
  const [waves, setWaves] = useState([]);
  const [kits, setKits] = useState([]);
  const [busy, setBusy] = useState(false);

  const [waveForm, setWaveForm] = useState({ warehouseCode: 'KHO-PT01', pickerName: 'Nguyễn Văn Kho', orderNos: 'SO-2026-001' });
  const [scanInput, setScanInput] = useState('');
  const [kitForm, setKitForm] = useState({ kitCode: 'KIT-BD-10K', kitName: 'Bộ bảo dưỡng định kỳ 10.000 km', componentSku: 'PT-OIL-5W30', componentQty: 4 });
  const [kitActionQty, setKitActionQty] = useState(5);

  const [vinQuery, setVinQuery] = useState('');
  const [vinResult, setVinResult] = useState(null);
  const [skuQuery, setSkuQuery] = useState('58101-OLD');
  const [superResult, setSuperResult] = useState(null);

  const normalizeWave = (raw) => {
    const b = raw?.batch || raw || {};
    const lines = raw?.lines || [];
    return {
      ...b,
      batch: raw?.batch || b,
      lines,
      id: b.id,
      waveNo: b.waveCode || b.waveNo || (b.id != null ? `#${b.id}` : '—'),
      warehouseCode: b.warehouseCode || (b.warehouseId != null ? `KHO-${b.warehouseId}` : '—'),
      pickerName: b.assignedPicker || b.pickerName || '—',
      pickedCount: b.pickedLines ?? b.pickedCount ?? 0,
      totalLines: b.totalLines ?? lines.length ?? 0,
      status: b.status || 'Open',
    };
  };

  const load = useCallback(async () => {
    const [p, w, k] = await Promise.all([
      safeGetList('/api/p2/putaway-suggestions'),
      safeGetList('/api/p2/wave-picks'),
      safeGetList('/api/p2/kits'),
    ]);
    setPutaways(p);
    setWaves(w.map(normalizeWave));
    setKits(k);
  }, []);

  useEffect(() => { load(); }, [load]);

  useEffect(() => {
    setSubbarActions?.(
      <>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'putaway-wave'
            ? waves.map(w => [w.waveNo || w.id, w.warehouseCode || '—', w.pickerName || '—', w.pickedCount ?? 0, w.totalLines ?? 0, viStatus(w.status)])
            : kits.map(k => [k.kitCode || k.id, k.kitName || k.name || '—', fmtNum(k.onHandQty ?? k.qty), fmtMoney(k.unitPrice || 0), viStatus(k.status || 'Active')]);
          const cols = tab === 'putaway-wave'
            ? ['Số phiếu lấy hàng gộp', 'Kho', 'Nhân viên lấy hàng', 'Đã quét', 'Tổng dòng', 'Trạng thái']
            : ['Mã bộ phụ tùng', 'Tên bộ phụ tùng định kỳ', 'Tồn sẵn có', 'Đơn giá bộ', 'Trạng thái'];
          return downloadTableExport('xlsx', `Kho thông minh & Bộ phụ tùng (${tab})`, cols, rows);
        }}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'putaway-wave'
            ? waves.map(w => [w.waveNo || w.id, w.warehouseCode || '—', w.pickerName || '—', viStatus(w.status)])
            : kits.map(k => [k.kitCode || k.id, k.kitName || k.name || '—', fmtNum(k.onHandQty ?? k.qty), viStatus(k.status || 'Active')]);
          const cols = tab === 'putaway-wave'
            ? ['Số phiếu lấy hàng gộp', 'Kho', 'Nhân viên', 'Trạng thái']
            : ['Mã bộ', 'Tên bộ phụ tùng', 'Tồn sẵn có', 'Trạng thái'];
          return downloadTableExport('pdf', `Kho thông minh & Bộ phụ tùng (${tab})`, cols, rows);
        }}>In / Tải PDF</button>
      </>
    );
  }, [tab, waves, kits, setSubbarActions]);

  async function confirmPutaway(item) {
    const sku = item.partSku || item.sku || item.partCode;
    const qty = Number(item.qty);
    if (!sku || !Number.isFinite(qty) || qty <= 0) {
      flash?.(false, 'Thiếu mã phụ tùng hoặc số lượng cất hàng hợp lệ.');
      return;
    }
    setBusy(true);
    try {
      await api.post('/api/p2/putaway-suggestions/confirm', {
        binId: item.binId,
        partId: item.partId,
        partSku: sku,
        suggestedBinCode: item.suggestedBinCode || item.binCode,
        warehouseCode: item.warehouseCode || waveForm.warehouseCode,
        qty,
      });
      flash?.(true, `Đã xác nhận cất hàng ${sku} lên kệ ${item.suggestedBinCode || item.binCode}.`);
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function createWave(e) {
    e.preventDefault();
    setBusy(true);
    try {
      await api.post('/api/p2/wave-picks', {
        warehouseCode: waveForm.warehouseCode,
        pickerName: waveForm.pickerName,
        orderNos: waveForm.orderNos.split(',').map(s => s.trim()).filter(Boolean),
      });
      flash?.(true, 'Đã tạo phiếu lấy hàng gộp theo tuyến kệ tối ưu.');
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function scanWave(w) {
    setBusy(true);
    try {
      const key = w.batch?.id ?? w.id ?? w.batch?.waveCode ?? w.waveNo;
      await api.post(`/api/p2/wave-picks/${encodeURIComponent(key)}/scan`, {
        barcode: scanInput.trim() || 'PT-OIL-5W30',
        qty: 1,
      });
      flash?.(true, `Đã quét mã vạch xác nhận lấy hàng trên phiếu ${key}.`);
      setScanInput('');
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function confirmWavePod(w) {
    setBusy(true);
    try {
      const key = w.batch?.id ?? w.id ?? w.batch?.waveCode ?? w.waveNo;
      await api.post(`/api/p2/wave-picks/${encodeURIComponent(key)}/pod`, { signedBy: 'Đại diện nhận hàng' });
      flash?.(true, `Đã xác nhận đã giao hàng cho phiếu ${key}.`);
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function createKit(e) {
    e.preventDefault();
    setBusy(true);
    try {
      await api.post('/api/p2/kits', {
        kitCode: kitForm.kitCode,
        kitName: kitForm.kitName,
        components: [{ partSku: kitForm.componentSku, qtyPerKit: Number(kitForm.componentQty || 1) }],
      });
      flash?.(true, 'Đã khai báo bộ phụ tùng định kỳ.');
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function runKitAction(kit, mode) {
    setBusy(true);
    try {
      const key = kit.kitPartCode || kit.kitCode || kit.kitPartId || kit.id;
      await api.post(`/api/p2/kit-boms/${mode === 'assemble' ? 'bundle' : 'unbundle'}`, {
        kitPartId: kit.kitPartId ?? kit.id,
        warehouseCode: waveForm.warehouseCode,
        qty: Number(kitActionQty || 1),
      });
      flash?.(true, mode === 'assemble' ? `Đã đóng gói ${kitActionQty} bộ ${key}.` : `Đã tách ${kitActionQty} bộ ${key} về phụ tùng lẻ.`);
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function lookupVin(e) {
    e.preventDefault();
    if (!vinQuery.trim()) return;
    setBusy(true);
    try {
      const res = await api.get(`/api/p2/vin-lookup?vin=${encodeURIComponent(vinQuery.trim())}`);
      setVinResult(res);
    } catch (err) {
      flash?.(false, err.message);
      setVinResult(null);
    } finally {
      setBusy(false);
    }
  }

  async function lookupSupersession(e) {
    e.preventDefault();
    if (!skuQuery.trim()) return;
    setBusy(true);
    try {
      const res = await api.get(`/api/v1/supersession/trace/${encodeURIComponent(skuQuery.trim())}`);
      setSuperResult(res);
    } catch (err) {
      flash?.(false, err.message);
      setSuperResult(null);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div>
      <PageHeader
        title="Kho thông minh, Bộ phụ tùng định kỳ & Tra cứu số khung xe"
        subtitle="Gợi ý cất hàng lên kệ · Phiếu lấy hàng gộp quét mã vạch & xác nhận đã giao hàng · Đóng gói/Tách bộ phụ tùng · Tra cứu mã phụ tùng thay thế & Số khung xe (VIN)"
      />
      <Tabs
        value={tab}
        onChange={setTab}
        items={[
          { value: 'putaway-wave', label: `Cất hàng lên kệ & Phiếu lấy hàng gộp (${putaways.length + waves.length})` },
          { value: 'kits', label: `Bộ phụ tùng định kỳ (${kits.length})` },
          { value: 'vin-supersession', label: 'Tra cứu mã phụ tùng thay thế & Số khung xe (VIN)' },
        ]}
      />

      {tab === 'putaway-wave' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="card">
            <h3>Gợi ý cất hàng lên kệ tự động</h3>
            <DataTable
              columns={[
                { key: 'grnNo', label: 'Phiếu nhập kho', render: r => r.grnNo || '—' },
                { key: 'partSku', label: 'Mã phụ tùng' },
                { key: 'qty', label: 'Số lượng', render: r => fmtNum(r.qty) },
                { key: 'suggestedBinCode', label: 'Kệ gợi ý', render: r => <b>{r.suggestedBinCode || r.binCode || '—'}</b> },
                { key: 'reason', label: 'Lý do gợi ý', render: r => r.reason || 'Ưu tiên kệ gần lối lấy hàng' },
                { key: 'status', label: 'Trạng thái', render: r => <StatusBadge status={r.status || 'Pending'} /> },
                {
                  key: 'act',
                  label: 'Thao tác',
                  render: r => r.status !== 'Completed' && r.status !== 'Posted'
                    ? <button type="button" className="btn xs" disabled={busy} onClick={() => confirmPutaway(r)}>Xác nhận cất hàng lên kệ</button>
                    : 'Đã xếp kệ',
                },
              ]}
              rows={putaways}
              empty={<EmptyState text="Hiện không có đề xuất cất hàng lên kệ nào đang chờ." />}
            />
          </div>

          <div className="card">
            <h3>Phiếu lấy hàng gộp — Quét mã vạch & Xác nhận đã giao hàng</h3>
            <form className="form-grid" style={{ marginBottom: 12 }} onSubmit={createWave}>
              <input placeholder="Mã kho" value={waveForm.warehouseCode} onChange={e => setWaveForm(f => ({ ...f, warehouseCode: e.target.value }))} />
              <input placeholder="Nhân viên lấy hàng" value={waveForm.pickerName} onChange={e => setWaveForm(f => ({ ...f, pickerName: e.target.value }))} />
              <input placeholder="Danh sách đơn hàng (ngăn cách dấu phẩy)" value={waveForm.orderNos} onChange={e => setWaveForm(f => ({ ...f, orderNos: e.target.value }))} />
              <button type="submit" className="btn" disabled={busy}>+ Tạo phiếu lấy hàng gộp</button>
            </form>
            <div className="row" style={{ gap: 8, marginBottom: 12, flexWrap: 'wrap' }}>
              <input
                style={{ maxWidth: 280 }}
                placeholder="Quét hoặc nhập mã vạch phụ tùng..."
                value={scanInput}
                onChange={e => setScanInput(e.target.value)}
              />
              <span className="muted" style={{ fontSize: 12.5 }}>Nhập mã vạch rồi bấm "Quét mã vạch" trên dòng phiếu tương ứng.</span>
            </div>
            <DataTable
              columns={[
                { key: 'waveNo', label: 'Số phiếu lấy hàng gộp', render: r => r.waveNo || `#${r.id}` },
                { key: 'warehouseCode', label: 'Kho' },
                { key: 'pickerName', label: 'Nhân viên lấy hàng', render: r => r.pickerName || '—' },
                { key: 'progress', label: 'Tiến độ quét', render: r => `${r.pickedCount ?? 0} / ${r.totalLines ?? 0}` },
                { key: 'status', label: 'Trạng thái', render: r => <StatusBadge status={r.status} /> },
                {
                  key: 'act',
                  label: 'Thao tác',
                  render: r => (
                    <div className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
                      {(r.status === 'Open' || r.status === 'Picking' || r.status === 'Planned') && (
                        <button type="button" className="btn xs ghost" disabled={busy} onClick={() => scanWave(r)}>Quét mã vạch</button>
                      )}
                      {r.status !== 'Dispatched' && r.status !== 'Delivered' && r.status !== 'Closed' && (
                        <button type="button" className="btn xs" disabled={busy} onClick={() => confirmWavePod(r)}>Xác nhận đã giao hàng</button>
                      )}
                    </div>
                  ),
                },
              ]}
              rows={waves}
              empty={<EmptyState text="Chưa có phiếu lấy hàng gộp nào." />}
            />
          </div>
        </div>
      )}

      {tab === 'kits' && (
        <div className="card">
          <h3>Quản lý bộ phụ tùng định kỳ (Đóng gói bộ / Tách bộ)</h3>
          <form className="form-grid" style={{ marginBottom: 12 }} onSubmit={createKit}>
            <input placeholder="Mã bộ phụ tùng" value={kitForm.kitCode} onChange={e => setKitForm(f => ({ ...f, kitCode: e.target.value }))} />
            <input placeholder="Tên bộ phụ tùng định kỳ" value={kitForm.kitName} onChange={e => setKitForm(f => ({ ...f, kitName: e.target.value }))} />
            <input placeholder="Mã phụ tùng thành phần" value={kitForm.componentSku} onChange={e => setKitForm(f => ({ ...f, componentSku: e.target.value }))} />
            <input type="number" placeholder="SL thành phần / 1 bộ" value={kitForm.componentQty} onChange={e => setKitForm(f => ({ ...f, componentQty: e.target.value }))} />
            <button type="submit" className="btn" disabled={busy}>+ Tạo bộ phụ tùng</button>
          </form>
          <div className="row" style={{ gap: 8, marginBottom: 12, alignItems: 'center' }}>
            <label style={{ margin: 0 }}>Số lượng đóng gói / tách bộ:</label>
            <input type="number" min="1" style={{ maxWidth: 100 }} value={kitActionQty} onChange={e => setKitActionQty(e.target.value)} />
          </div>
          <DataTable
            columns={[
              { key: 'kitCode', label: 'Mã bộ phụ tùng', render: r => r.kitCode || `#${r.id}` },
              { key: 'kitName', label: 'Tên bộ phụ tùng định kỳ', render: r => r.kitName || r.name || '—' },
              { key: 'componentsCount', label: 'Số thành phần', render: r => r.components?.length ?? r.componentsCount ?? '—' },
              { key: 'onHandQty', label: 'Tồn sẵn có', render: r => fmtNum(r.onHandQty ?? r.qty) },
              { key: 'status', label: 'Trạng thái', render: r => <StatusBadge status={r.status || 'Active'} /> },
              {
                key: 'act',
                label: 'Đóng gói / Tách bộ',
                render: r => (
                  <div className="row" style={{ gap: 6 }}>
                    <button type="button" className="btn xs" disabled={busy} onClick={() => runKitAction(r, 'assemble')}>Đóng gói bộ</button>
                    <button type="button" className="btn xs ghost" disabled={busy} onClick={() => runKitAction(r, 'disassemble')}>Tách bộ</button>
                  </div>
                ),
              },
            ]}
            rows={kits}
            empty={<EmptyState text="Chưa có bộ phụ tùng định kỳ nào." />}
          />
        </div>
      )}

      {tab === 'vin-supersession' && (
        <div className="grid-2" style={{ gap: 14 }}>
          <div className="card">
            <h3>Tra cứu phụ tùng theo Số khung xe (VIN)</h3>
            <form className="row" style={{ gap: 8, marginBottom: 12 }} onSubmit={lookupVin}>
              <input placeholder="Nhập số khung xe (17 ký tự, VD: RLH...)" value={vinQuery} onChange={e => setVinQuery(e.target.value)} />
              <button type="submit" className="btn" disabled={busy}>Tra cứu</button>
            </form>
            {vinResult ? (() => {
              const veh = vinResult.matchedVehicles?.[0];
              const vehicleLabel = veh
                ? `${veh.brand ? `${veh.brand} ` : ''}${veh.modelName || ''}`.trim()
                : (vinResult.modelName || vinResult.vehicleModel || 'Không xác định');
              const yearLabel = veh && (veh.yearFrom || veh.yearTo)
                ? `${veh.yearFrom || ''}${veh.yearTo && veh.yearTo !== veh.yearFrom ? ` - ${veh.yearTo}` : ''}`
                : (vinResult.modelYear || '—');
              const partRows = vinResult.matchedParts || vinResult.parts || vinResult.compatibleParts || vinResult.items || [];
              return (
                <div>
                  <div style={{ marginBottom: 10 }}>
                    <strong>Dòng xe:</strong> {vehicleLabel || 'Không xác định'} · <strong>Đời xe:</strong> {yearLabel}
                  </div>
                  <DataTable
                    columns={[
                      { key: 'sku', label: 'Mã phụ tùng', render: r => r.sku || r.partSku || '—' },
                      { key: 'name', label: 'Tên phụ tùng', render: r => r.name || r.partName || '—' },
                      { key: 'position', label: 'Vị trí lắp đặt', render: r => r.position || r.notes || (Array.isArray(r.fitmentModels) && r.fitmentModels.length ? r.fitmentModels.join(', ') : r.matchSource || '—') },
                    ]}
                    rows={partRows}
                    empty={<EmptyState text="Không tìm thấy phụ tùng tương thích cho số khung xe này." />}
                  />
                </div>
              );
            })() : (
              <EmptyState text="Nhập số khung xe (VIN) để tra cứu danh sách phụ tùng tương thích." />
            )}
          </div>

          <div className="card">
            <h3>Tra cứu chuỗi mã phụ tùng thay thế</h3>
            <form className="row" style={{ gap: 8, marginBottom: 12 }} onSubmit={lookupSupersession}>
              <input placeholder="Nhập mã phụ tùng cũ hoặc mới..." value={skuQuery} onChange={e => setSkuQuery(e.target.value)} />
              <button type="submit" className="btn" disabled={busy}>Truy vết</button>
            </form>
            {superResult ? (
              <div>
                <div style={{ marginBottom: 10 }}>
                  <strong>Mã hiện hành mới nhất:</strong> <code>{superResult.latestSku || superResult.currentSku || skuQuery}</code>
                </div>
                <DataTable
                  columns={[
                    { key: 'oldSku', label: 'Mã cũ', render: r => r.oldSku || r.fromSku || r },
                    { key: 'newSku', label: 'Mã thay thế', render: r => r.newSku || r.toSku || '—' },
                    { key: 'interchangeable', label: 'Thay thế hai chiều', render: r => r.isBidirectional || r.interchangeable ? 'Có' : 'Một chiều' },
                  ]}
                  rows={Array.isArray(superResult.chain) ? superResult.chain.map((x, i) => (typeof x === 'string' ? { oldSku: x, newSku: superResult.chain[i + 1] || 'Mới nhất' } : x)) : (superResult.items || [])}
                  empty={<EmptyState text="Mã phụ tùng này hiện chưa có lịch sử thay thế." />}
                />
              </div>
            ) : (
              <EmptyState text="Nhập mã phụ tùng để truy vết chuỗi mã thay thế." />
            )}
          </div>
        </div>
      )}
    </div>
  );
}

// =========================================================================
// 3. KHIẾU NẠI CHẤT LƯỢNG, THU HỒI PHỤ TÙNG LỖI & HÓA ĐƠN ĐIỆN TỬ (TT78)
// =========================================================================
export function QualityRecallAndEInvoicePage({ setSubbarActions, flash }) {
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const tab = searchParams.get('tab') || 'claims';
  const setTab = (next) => setSearchParams({ tab: next }, { replace: true });
  const [claims, setClaims] = useState([]);
  const [recalls, setRecalls] = useState([]);
  const [eInvoices, setEInvoices] = useState([]);
  const [busy, setBusy] = useState(false);

  const [claimForm, setClaimForm] = useState({
    refDocNo: '',
    partSku: 'PT-BRAKE-PAD',
    lotNo: 'LOT-2026-01',
    defectQty: 2,
    defectReason: 'Nứt bề mặt má phanh khi kiểm tra đầu vào',
  });

  const load = useCallback(async () => {
    const [c, r, inv] = await Promise.all([
      safeGetList('/api/p2/quality-claims'),
      safeGetList('/api/p2/recalls'),
      safeGetList('/api/wave2/tt78/invoices'),
    ]);
    setClaims(c);
    setRecalls(r);
    setEInvoices(inv);
  }, []);

  useEffect(() => { load(); }, [load]);

  useEffect(() => {
    setSubbarActions?.(
      <>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'claims'
            ? claims.map(x => [x.claimCode || x.claimNo || x.id, x.partCode || x.partSku, x.lotNumber || x.lotNo || '—', x.qtyAffected ?? x.defectQty ?? 0, x.defectCategory || x.defectReason || '—', viStatus(x.status)])
            : tab === 'recalls'
              ? recalls.map(x => [x.recallCode || x.recallNo || x.id, x.partCode || x.partSku, x.affectedLotPattern || x.lotNo || '—', x.quarantinedQty ?? 0, x.title || x.reason || '—', viStatus(x.status)])
              : eInvoices.map(x => [x.invoiceNo || x.docNo || x.id, `${x.formNo || '1'}${x.invoiceSeries || x.invoiceSerial || ''}`, x.buyerName || x.dealerCode || '—', x.totalAmount ?? x.grandTotal ?? 0, fmtDate(x.issuedAt || x.createdAt), viStatus(x.status || 'Accepted')]);
          const cols = tab === 'claims'
            ? ['Mã khiếu nại', 'Mã phụ tùng', 'Số lô', 'Số lượng lỗi', 'Mô tả lỗi', 'Trạng thái']
            : tab === 'recalls'
              ? ['Mã thu hồi', 'Mã phụ tùng', 'Mẫu lô lỗi', 'SL đã cách ly', 'Tiêu đề chiến dịch', 'Trạng thái']
              : ['Số hóa đơn điện tử', 'Mẫu số / Ký hiệu', 'Người mua / Đại lý', 'Tổng thanh toán', 'Ngày phát hành', 'Trạng thái'];
          return downloadTableExport('xlsx', `Chất lượng, Thu hồi & Hóa đơn điện tử (${tab})`, cols, rows);
        }}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'claims'
            ? claims.map(x => [x.claimCode || x.claimNo || x.id, x.partCode || x.partSku, x.qtyAffected ?? x.defectQty ?? 0, viStatus(x.status)])
            : tab === 'recalls'
              ? recalls.map(x => [x.recallCode || x.recallNo || x.id, x.partCode || x.partSku, x.affectedLotPattern || x.lotNo || '—', viStatus(x.status)])
              : eInvoices.map(x => [x.invoiceNo || x.docNo || x.id, x.buyerName || x.dealerCode || '—', fmtMoney(x.totalAmount ?? x.grandTotal), viStatus(x.status || 'Accepted')]);
          const cols = tab === 'claims'
            ? ['Mã khiếu nại', 'Mã phụ tùng', 'SL lỗi', 'Trạng thái']
            : tab === 'recalls'
              ? ['Mã thu hồi', 'Mã phụ tùng', 'Mẫu lô', 'Trạng thái']
              : ['Số hóa đơn', 'Khách hàng', 'Tổng tiền', 'Trạng thái'];
          return downloadTableExport('pdf', `Chất lượng, Thu hồi & Hóa đơn điện tử (${tab})`, cols, rows);
        }}>In / Tải PDF</button>
      </>
    );
  }, [tab, claims, recalls, eInvoices, setSubbarActions]);

  async function createClaim(e) {
    e.preventDefault();
    setBusy(true);
    try {
      await api.post('/api/p2/quality-claims', {
        ...claimForm,
        defectQty: Number(claimForm.defectQty || 1),
      });
      flash?.(true, 'Đã tạo phiếu khiếu nại chất lượng phụ tùng.');
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function resolveClaim(item, status) {
    setBusy(true);
    try {
      const key = item.id || item.claimNo;
      await api.post(`/api/p2/quality-claims/${encodeURIComponent(key)}/resolve`, { nextStatus: status });
      flash?.(true, `Đã cập nhật khiếu nại ${item.claimCode || key} sang trạng thái: ${viStatus(status)}.`);
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  async function quarantineRecall(item) {
    setBusy(true);
    try {
      const key = item.recallCode || item.id;
      await api.post(`/api/p2/recalls/${encodeURIComponent(key)}/quarantine`, {});
      flash?.(true, `Đã cách ly toàn bộ tồn kho thuộc lô thu hồi ${item.affectedLotPattern || key}.`);
      await load();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div>
      <PageHeader
        title="Khiếu nại chất lượng, Thu hồi phụ tùng lỗi & Hóa đơn điện tử (TT78)"
        subtitle="Quản lý khiếu nại chất lượng phụ tùng · Thu hồi và cách ly tồn kho theo lô lỗi · Tra cứu hóa đơn điện tử chuẩn Thông tư 78 đã phát hành"
      />
      <Tabs
        value={tab}
        onChange={setTab}
        items={[
          { value: 'claims', label: `Khiếu nại chất lượng (${claims.length})` },
          { value: 'recalls', label: `Thu hồi phụ tùng lỗi theo lô (${recalls.length})` },
          { value: 'einvoices', label: `Hóa đơn điện tử (TT78) (${eInvoices.length})` },
        ]}
      />

      {tab === 'claims' && (
        <div className="card">
          <h3>Lập phiếu khiếu nại chất lượng phụ tùng</h3>
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={createClaim}>
            <input placeholder="Số chứng từ / Phiếu nhập kho" value={claimForm.refDocNo} onChange={e => setClaimForm(f => ({ ...f, refDocNo: e.target.value }))} />
            <input placeholder="Mã phụ tùng" value={claimForm.partSku} onChange={e => setClaimForm(f => ({ ...f, partSku: e.target.value }))} />
            <input placeholder="Số lô sản xuất" value={claimForm.lotNo} onChange={e => setClaimForm(f => ({ ...f, lotNo: e.target.value }))} />
            <input type="number" placeholder="Số lượng lỗi" value={claimForm.defectQty} onChange={e => setClaimForm(f => ({ ...f, defectQty: e.target.value }))} />
            <input placeholder="Mô tả lỗi chất lượng" value={claimForm.defectReason} onChange={e => setClaimForm(f => ({ ...f, defectReason: e.target.value }))} />
            <button type="submit" className="btn" disabled={busy}>+ Lập khiếu nại chất lượng</button>
          </form>
          <DataTable
            columns={[
              { key: 'claimCode', label: 'Mã khiếu nại', render: r => r.claimCode || r.claimNo || `#${r.id}` },
              { key: 'partCode', label: 'Mã phụ tùng', render: r => r.partCode || r.partSku },
              { key: 'lotNumber', label: 'Số lô', render: r => r.lotNumber || r.lotNo || '—' },
              { key: 'qtyAffected', label: 'SL lỗi', render: r => fmtNum(r.qtyAffected ?? r.defectQty) },
              { key: 'defectCategory', label: 'Mô tả lỗi', render: r => r.defectCategory || r.defectReason || '—' },
              { key: 'status', label: 'Trạng thái', render: r => <StatusBadge status={r.status} /> },
              {
                key: 'act',
                label: 'Xử lý',
                render: r => {
                  if (r.status === 'Submitted') {
                    return (
                      <div className="row" style={{ gap: 6 }}>
                        <button type="button" className="btn xs" disabled={busy} onClick={() => resolveClaim(r, 'Inspecting')}>Tiếp nhận giám định</button>
                        <button type="button" className="btn xs ghost" disabled={busy} onClick={() => resolveClaim(r, 'Rejected')}>Từ chối</button>
                      </div>
                    );
                  }
                  if (r.status === 'Inspecting') {
                    return (
                      <div className="row" style={{ gap: 6 }}>
                        <button type="button" className="btn xs" disabled={busy} onClick={() => resolveClaim(r, 'Approved')}>Phê duyệt</button>
                        <button type="button" className="btn xs ghost" disabled={busy} onClick={() => resolveClaim(r, 'Rejected')}>Từ chối</button>
                      </div>
                    );
                  }
                  if (r.status === 'Approved') {
                    return (
                      <div className="row" style={{ gap: 6 }}>
                        <button type="button" className="btn xs" disabled={busy} onClick={() => resolveClaim(r, 'Settled')}>Đã giải quyết</button>
                      </div>
                    );
                  }
                  return 'Hoàn tất';
                },
              },
            ]}
            rows={claims}
            empty={<EmptyState text="Chưa có phiếu khiếu nại chất lượng nào." />}
          />
        </div>
      )}

      {tab === 'recalls' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h3 className="card-title">Chiến dịch Thu hồi phụ tùng lỗi theo lô & Kho cách ly</h3>
              <div className="muted">Mở chi tiết chiến dịch để xem danh sách lô/kệ ảnh hưởng và thực hiện cách ly toàn bộ tồn kho lỗi.</div>
            </div>
            <button type="button" className="btn" onClick={() => navigate('/p2/recalls/new')}>+ Tạo chứng từ mới</button>
          </div>
          <DataTable
            noRowDetail
            onRowDoubleClick={(r) => navigate(`/p2/recalls/${encodeURIComponent(r.recallCode || r.id)}`)}
            columns={[
              { key: 'recallCode', label: 'Mã thu hồi', render: r => <Link to={`/p2/recalls/${encodeURIComponent(r.recallCode || r.id)}`} className="mono" style={{ color: 'var(--brand)', fontWeight: 700, textDecoration: 'none' }}>{r.recallCode || `#${r.id}`}</Link> },
              { key: 'partCode', label: 'Mã phụ tùng', render: r => r.partCode || r.partSku },
              { key: 'affectedLotPattern', label: 'Mẫu lô lỗi', render: r => <span className="mono">{r.affectedLotPattern || r.lotNo}</span> },
              { key: 'severity', label: 'Mức độ', render: r => r.severity || 'Cao' },
              { key: 'affectedQty', label: 'SL ảnh hưởng / Cách ly', render: r => `${fmtNum(r.affectedQty)} / ${fmtNum(r.quarantinedQty)}` },
              { key: 'title', label: 'Tiêu đề chiến dịch', render: r => r.title || r.reason || '—' },
              { key: 'status', label: 'Trạng thái', render: r => <StatusBadge status={r.status} /> },
              {
                key: 'act',
                label: 'Thao tác',
                render: r => (
                  <div className="row" style={{ gap: 6 }}>
                    <button type="button" className="btn xs ghost" onClick={() => navigate(`/p2/recalls/${encodeURIComponent(r.recallCode || r.id)}`)}>Xem chi tiết</button>
                    {r.status !== 'Quarantined' && r.status !== 'Closed'
                      ? <button type="button" className="btn xs danger" disabled={busy} onClick={() => quarantineRecall(r)}>Cách ly tồn kho</button>
                      : <span className="muted">Đã cách ly</span>}
                  </div>
                ),
              },
            ]}
            rows={recalls}
            empty={<EmptyState text="Chưa có lệnh thu hồi phụ tùng lỗi nào." />}
          />
        </div>
      )}

      {tab === 'einvoices' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h3 className="card-title">Danh sách Hóa đơn điện tử (TT78 2.1.0) đã phát hành</h3>
              <div className="muted">Mở chi tiết hóa đơn để kiểm định 8 tiêu chí XML TT78, xem mã XML ký số XAdES-BES & in PDF A4.</div>
            </div>
            <button type="button" className="btn" onClick={() => navigate('/p2/e-invoices/new')}>+ Tạo chứng từ mới</button>
          </div>
          <DataTable
            noRowDetail
            onRowDoubleClick={(r) => navigate(`/p2/e-invoices/${encodeURIComponent(r.invoiceNo || r.id)}`)}
            columns={[
              { key: 'invoiceNo', label: 'Số hóa đơn', render: r => <Link to={`/p2/e-invoices/${encodeURIComponent(r.invoiceNo || r.id)}`} className="mono" style={{ color: 'var(--brand)', fontWeight: 700, textDecoration: 'none' }}>{r.invoiceNo || `#${r.id}`}</Link> },
              { key: 'invoiceSeries', label: 'Mẫu số / Ký hiệu', render: r => `${r.formNo || '1'}${r.invoiceSeries || r.invoiceSerial || ''}` || '—' },
              { key: 'buyerName', label: 'Khách hàng / Đại lý', render: r => r.buyerName || r.dealerName || r.dealerCode || '—' },
              { key: 'buyerTaxCode', label: 'Mã số thuế', render: r => r.buyerTaxCode || '—' },
              { key: 'totalAmount', label: 'Tổng thanh toán', render: r => fmtMoney(r.totalAmount ?? r.grandTotal) },
              { key: 'taxAuthorityCode', label: 'Mã CQT', render: r => <span className="mono">{r.taxAuthorityCode || '—'}</span> },
              { key: 'issuedAt', label: 'Ngày phát hành', render: r => fmtDate(r.issuedAt || r.createdAt) },
              { key: 'status', label: 'Trạng thái', render: r => <StatusBadge status={r.status || 'Accepted'} /> },
              {
                key: 'act',
                label: 'Thao tác',
                render: r => (
                  <div className="row" style={{ gap: 6 }}>
                    <button type="button" className="btn xs ghost" onClick={() => navigate(`/p2/e-invoices/${encodeURIComponent(r.invoiceNo || r.id)}`)}>Xem chi tiết & XML</button>
                    <button
                      type="button"
                      className="btn xs"
                      onClick={() => openVinaPdfPreview(`/api/v1/export/einvoices/${encodeURIComponent(r.invoiceNo || r.id)}/slip.pdf`, `HĐĐT TT78 · ${r.invoiceNo}`, `hddt-${r.invoiceNo}.pdf`, { revokeOnClose: false })}
                    >
                      In A4
                    </button>
                  </div>
                ),
              },
            ]}
            rows={eInvoices}
            empty={<EmptyState text="Chưa có hóa đơn điện tử (TT78) nào được phát hành." />}
          />
        </div>
      )}
    </div>
  );
}
