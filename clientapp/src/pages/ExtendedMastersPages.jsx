import React, { useEffect, useState } from 'react';
import { api, exportCurrentTable, fmtDate, fmtDT, fmtMoney } from '../api';
import { Modal, PaginationBar, StatusBadge, usePagination } from '../components/UiComponents';

// ===== 1. TỒN KHO CHI TIẾT KHO – KỆ BIN – LÔ & PIN LFP =====
export function BinLotInventoryPage({ setSubbarActions, flash }) {
  const [tab, setTab] = useState('balances');
  const [data, setData] = useState({ balances: [], lots: [], recentBinTransfers: [], rechargeDueCount: 0, quarantineUnits: 0 });
  const [whFilter, setWhFilter] = useState('');
  const [condFilter, setCondFilter] = useState('');
  const [q, setQ] = useState('');
  const [transferModal, setTransferModal] = useState(null);

  async function load() {
    try {
      const qs = new URLSearchParams();
      if (whFilter) qs.set('warehouseCode', whFilter);
      if (condFilter) qs.set('condition', condFilter);
      if (q.trim()) qs.set('q', q.trim());
      const res = await api('/api/v1/inventory/bin-lots?' + qs.toString());
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [whFilter, condFilter]);

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Ton kho theo Ke Bin va Lo',
              ['SKU', 'Tên phụ tùng', 'Kho', 'Kệ Bin', 'Số Lô', 'Tình trạng', 'Tồn', 'Giữ chỗ', 'Khả dụng', 'Giá trị vốn'],
              (data.balances || []).map((b) => [b.partSku, b.partName, b.warehouseCode, b.binCode, b.lotNo, b.stockCondition, b.qtyOnHand, b.qtyReserved, b.qtyAvailable, b.costValue])
            )
          }
        >
          Xuất Excel Bin/Lô
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'TON KHO CHI TIET THEO KHO - KE BIN - LO',
              ['SKU', 'Kho', 'Kệ Bin', 'Lô', 'Tình trạng', 'Tồn', 'Khả dụng'],
              (data.balances || []).map((b) => [b.partSku, b.warehouseCode, b.binCode, b.lotNo, b.stockCondition, b.qtyOnHand, b.qtyAvailable])
            )
          }
        >
          In PDF Bin/Lô
        </button>
      </>
    );
  }, [data]);

  const balPag = usePagination(data.balances || [], 15);
  const lotPag = usePagination(data.lots || [], 15);

  async function submitTransfer(e) {
    e.preventDefault();
    try {
      const r = await api('/api/v1/inventory/bin-transfer', {
        method: 'POST',
        body: { ...transferModal, qty: Number(transferModal.qty || 1) },
      });
      setTransferModal(null);
      flash(true, `Đã chuyển ${r.qty} ${r.partSku} từ kệ ${r.fromBinCode} → ${r.toBinCode}.`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function rechargeLot(lotId) {
    try {
      const r = await api(`/api/v1/inventory/lots/${lotId}/recharge`, { method: 'POST' });
      flash(true, `Đã xác nhận sạc bảo dưỡng cho lô ${r.lotNo} (${r.partSku}).`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-label">Số vị trí Kệ / Lô đang lưu</div>
          <div className="kpi-val">{(data.balances || []).length} vị trí</div>
          <div className="kpi-sub">Phân tách hàng Tốt vs Cách ly IQC</div>
        </div>
        <div className="kpi">
          <div className="kpi-label">Hàng lỗi đang Cách ly (Q1-01)</div>
          <div className="kpi-val" style={{ color: 'var(--warn)' }}>{data.quarantineUnits} đơn vị</div>
          <div className="kpi-sub">Tách riêng khỏi tồn khả dụng</div>
        </div>
        <div className="kpi" onClick={() => setTab('lots')}>
          <div className="kpi-label">Cảnh báo Sạc bảo dưỡng Pin LFP (&gt;60d)</div>
          <div className="kpi-val" style={{ color: data.rechargeDueCount > 0 ? 'var(--err)' : 'var(--ok)' }}>{data.rechargeDueCount} lô đến hạn</div>
          <div className="kpi-sub">Ắc quy AGM &amp; Pin Lithium 12V/48V</div>
        </div>
      </div>

      <div className="row" style={{ marginBottom: 12 }}>
        <button type="button" className={`btn sm ${tab === 'balances' ? '' : 'ghost'}`} onClick={() => setTab('balances')}>Tồn kho theo Kệ Bin ({(data.balances || []).length})</button>
        <button type="button" className={`btn sm ${tab === 'lots' ? '' : 'ghost'}`} onClick={() => setTab('lots')}>Lô &amp; Hạn sử dụng / Pin ({(data.lots || []).length})</button>
        <button type="button" className={`btn sm ${tab === 'transfers' ? '' : 'ghost'}`} onClick={() => setTab('transfers')}>Nhật ký chuyển kệ ({(data.recentBinTransfers || []).length})</button>
      </div>

      {tab === 'balances' && (
        <>
          <div className="filter-bar">
            <div className="f-item">
              <label>Tìm SKU / Kệ Bin / Lô</label>
              <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="VD: A1-01, PT-OIL..." />
            </div>
            <div className="f-item" style={{ maxWidth: 180 }}>
              <label>Kho</label>
              <select value={whFilter} onChange={(e) => setWhFilter(e.target.value)}>
                <option value="">Tất cả kho</option>
                <option value="KHO-PT01">KHO-PT01</option>
                <option value="KHO-PT02">KHO-PT02</option>
                <option value="KHO-PT03">KHO-PT03</option>
              </select>
            </div>
            <div className="f-item" style={{ maxWidth: 180 }}>
              <label>Tình trạng hàng</label>
              <select value={condFilter} onChange={(e) => setCondFilter(e.target.value)}>
                <option value="">Tất cả</option>
                <option value="Good">Hàng tốt (Good)</option>
                <option value="Quarantine">Cách ly (Quarantine)</option>
              </select>
            </div>
            <button type="button" className="btn sm" onClick={load}>Tìm / Lọc</button>
          </div>

          <div className="card" style={{ padding: 0 }}>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>SKU / Phụ tùng</th>
                    <th>Kho</th>
                    <th>Kệ Bin</th>
                    <th>Lô (Lot)</th>
                    <th>Tình trạng</th>
                    <th className="right">Tồn / Khả dụng</th>
                    <th className="right">Giá trị vốn</th>
                    <th className="right">Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {balPag.paged.map((b) => (
                    <tr key={b.id}>
                      <td><b className="mono">{b.partSku}</b><div className="muted">{b.partName}</div></td>
                      <td className="mono">{b.warehouseCode}</td>
                      <td className="mono"><b>{b.binCode}</b></td>
                      <td className="mono">{b.lotNo}</td>
                      <td><StatusBadge status={b.stockCondition} /></td>
                      <td className="right tnum"><b>{b.qtyAvailable}</b> / {b.qtyOnHand} {b.unit}</td>
                      <td className="right tnum">{fmtMoney(b.costValue)}</td>
                      <td className="right">
                        <button
                          type="button"
                          className="btn xs ghost"
                          onClick={() => setTransferModal({ partSku: b.partSku, warehouseCode: b.warehouseCode, fromBinCode: b.binCode, toBinCode: b.stockCondition === 'Quarantine' ? 'A1-01' : 'A1-05', lotNo: b.lotNo, stockCondition: 'Good', qty: Math.min(2, Math.max(1, b.qtyAvailable)), reason: 'Tối ưu sắp xếp kệ kho' })}
                        >
                          Chuyển kệ
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <PaginationBar {...balPag} onPageChange={balPag.setPage} onPageSizeChange={balPag.setPageSize} />
          </div>
        </>
      )}

      {tab === 'lots' && (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Số Lô / GRN</th>
                  <th>SKU / Tên phụ tùng</th>
                  <th>Ngày SX / Hạn SD</th>
                  <th>Lần sạc gần nhất</th>
                  <th>Trạng thái</th>
                  <th className="right">Bảo dưỡng Pin</th>
                </tr>
              </thead>
              <tbody>
                {lotPag.paged.map((l) => (
                  <tr key={l.id}>
                    <td className="mono"><b>{l.lotNo}</b><div className="muted">{l.grnNo || '—'}</div></td>
                    <td><b className="mono">{l.partSku}</b><div className="muted">{l.partName}</div></td>
                    <td className="mono">{fmtDate(l.manufacturedDate)} → {l.expiryDate ? fmtDate(l.expiryDate) : 'Không HSD'}</td>
                    <td className="mono">{l.lastChargeDate ? `${fmtDate(l.lastChargeDate)} (${l.daysSinceCharge}d trước)` : '—'}</td>
                    <td><StatusBadge status={l.status} /></td>
                    <td className="right">
                      {l.lastChargeDate && (
                        <button type="button" className="btn xs warning" onClick={() => rechargeLot(l.id)}>Sạc bảo dưỡng</button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <PaginationBar {...lotPag} onPageChange={lotPag.setPage} onPageSizeChange={lotPag.setPageSize} />
        </div>
      )}

      {tab === 'transfers' && (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr><th>Mã chuyển</th><th>Thời gian</th><th>SKU</th><th>Kho</th><th>Kệ Nguồn → Đích</th><th className="right">SL</th><th>Lý do</th></tr>
              </thead>
              <tbody>
                {(data.recentBinTransfers || []).map((t) => (
                  <tr key={t.id}>
                    <td className="mono"><b>{t.transferNo}</b></td>
                    <td className="mono">{fmtDT(t.executedAt)}</td>
                    <td className="mono">{t.partSku}</td>
                    <td className="mono">{t.warehouseCode}</td>
                    <td className="mono"><b>{t.fromBinCode}</b> → <b>{t.toBinCode}</b></td>
                    <td className="right tnum"><b>{t.qty}</b></td>
                    <td>{t.reason || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {transferModal && (
        <Modal
          title={`Chuyển Kệ Bin Nội bộ — ${transferModal.partSku}`}
          small
          onClose={() => setTransferModal(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setTransferModal(null)}>Hủy</button>
              <button type="submit" form="btForm" className="btn sm">Xác nhận chuyển kệ</button>
            </>
          }
        >
          <form id="btForm" onSubmit={submitTransfer}>
            <div className="form-grid">
              <div><label>Từ kệ Bin</label><input value={transferModal.fromBinCode} readOnly /></div>
              <div><label>Đến kệ Bin đích *</label><input value={transferModal.toBinCode} onChange={(e) => setTransferModal({ ...transferModal, toBinCode: e.target.value.toUpperCase() })} required /></div>
              <div><label>Số lượng *</label><input type="number" min="1" value={transferModal.qty} onChange={(e) => setTransferModal({ ...transferModal, qty: e.target.value })} required /></div>
              <div><label>Lý do</label><input value={transferModal.reason} onChange={(e) => setTransferModal({ ...transferModal, reason: e.target.value })} /></div>
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 2. BẢNG GIÁ & CHÍNH SÁCH CHIẾT KHẤU =====
export function PriceListsPage({ setSubbarActions, flash }) {
  const [data, setData] = useState({ priceLists: [], items: [] });
  const [parts, setParts] = useState([]);
  const [plModal, setPlModal] = useState(null);
  const [itemModal, setItemModal] = useState(null);

  async function load() {
    try {
      const [res, pRes] = await Promise.all([api('/api/v1/master/price-lists'), api('/api/parts?pageSize=200')]);
      setData(res);
      setParts(pRes.items || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, []);

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Bang gia va Chiet khau',
              ['Bảng giá', 'SKU', 'Tên phụ tùng', 'SL tối thiểu', 'Đơn giá niêm yết', 'CK %', 'Giá Net', 'Giá vốn MAC'],
              (data.items || []).map((i) => [i.priceListCode, i.partSku, i.partName, i.minQty, i.unitPrice, i.discountPct, i.netPrice, i.costPrice])
            )
          }
        >
          Xuất Excel bảng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'CHINH SACH BANG GIA & CHIET KHAU B2B',
              ['Bảng giá', 'SKU', 'SL Min', 'Đơn giá', 'CK %', 'Giá Net', 'Cảnh báo vốn'],
              (data.items || []).map((i) => [i.priceListCode, i.partSku, i.minQty, fmtMoney(i.unitPrice), `${i.discountPct}%`, fmtMoney(i.netPrice), i.belowCostWarning ? 'DƯỚI VỐN' : 'Đạt'])
            )
          }
        >
          In PDF bảng
        </button>
        <button type="button" className="btn ghost sm" onClick={() => setItemModal({ priceListCode: data.priceLists[0]?.code || 'PL-DEALER-TIER1', partSku: parts[0]?.sku || 'PT-OIL-5W30', minQty: 10, unitPrice: parts[0]?.price || 250000, discountPct: 12 })}>
          + Thêm giá SKU bậc thang
        </button>
        <button type="button" className="btn sm" onClick={() => setPlModal({ code: '', name: '', channel: 'Dealer_B2B', discountDefaultPct: 10, isActive: true })}>
          + Tạo Bảng giá mới
        </button>
      </>
    );
  }, [data, parts]);

  const pag = usePagination(data.items || [], 15);

  async function savePl(e) {
    e.preventDefault();
    try {
      await api('/api/v1/master/price-lists', { method: 'POST', body: { ...plModal, discountDefaultPct: Number(plModal.discountDefaultPct || 0) } });
      setPlModal(null);
      flash(true, 'Đã lưu bảng giá.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function saveItem(e) {
    e.preventDefault();
    try {
      const r = await api('/api/v1/master/price-list-items', { method: 'POST', body: { ...itemModal, minQty: Number(itemModal.minQty || 1), unitPrice: Number(itemModal.unitPrice || 0), discountPct: Number(itemModal.discountPct || 0) } });
      setItemModal(null);
      flash(true, r.belowCostWarning ? 'Đã lưu — CẢNH BÁO: Giá Net đang thấp hơn Giá vốn MAC!' : 'Đã lưu đơn giá bậc thang.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="kpi-grid">
        {(data.priceLists || []).map((pl) => (
          <div className="kpi" key={pl.id}>
            <div className="kpi-label"><span className="mono">{pl.code}</span> · {pl.channel}</div>
            <div className="kpi-val" style={{ fontSize: 16 }}>{pl.name}</div>
            <div className="kpi-sub">Chiết khấu chuẩn: <b>{pl.discountDefaultPct}%</b> · {pl.isActive ? 'Đang áp dụng' : 'Ngưng'}</div>
          </div>
        ))}
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Bảng giá</th><th>SKU / Tên phụ tùng</th><th className="right">SL tối thiểu</th>
                <th className="right">Giá niêm yết</th><th className="right">CK %</th>
                <th className="right">Giá Net áp dụng</th><th className="right">Giá vốn MAC</th><th>Kiểm soát biên LN</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((i) => (
                <tr key={i.id}>
                  <td className="mono"><b>{i.priceListCode}</b></td>
                  <td><b className="mono">{i.partSku}</b><div className="muted">{i.partName}</div></td>
                  <td className="right tnum">≥ {i.minQty}</td>
                  <td className="right tnum">{fmtMoney(i.unitPrice)}</td>
                  <td className="right tnum">{i.discountPct}%</td>
                  <td className="right tnum"><b>{fmtMoney(i.netPrice)}</b></td>
                  <td className="right tnum">{fmtMoney(i.costPrice)}</td>
                  <td>{i.belowCostWarning ? <span className="badge danger">Dưới giá vốn!</span> : <span className="badge success">Lãi dương</span>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>

      {plModal && (
        <Modal title="Bảng giá mới" small onClose={() => setPlModal(null)} footer={<><button type="button" className="btn gray sm" onClick={() => setPlModal(null)}>Hủy</button><button type="submit" form="plForm" className="btn sm">Lưu</button></>}>
          <form id="plForm" onSubmit={savePl}>
            <div style={{ marginBottom: 10 }}><label>Mã Bảng giá *</label><input value={plModal.code} onChange={(e) => setPlModal({ ...plModal, code: e.target.value.toUpperCase() })} required /></div>
            <div style={{ marginBottom: 10 }}><label>Tên Bảng giá *</label><input value={plModal.name} onChange={(e) => setPlModal({ ...plModal, name: e.target.value })} required /></div>
            <div style={{ marginBottom: 10 }}><label>Kênh áp dụng</label><select value={plModal.channel} onChange={(e) => setPlModal({ ...plModal, channel: e.target.value })}><option value="Dealer_B2B">Đại lý B2B</option><option value="Workshop_Retail">Xưởng Dịch vụ</option><option value="Warranty">Bảo hành Hãng</option></select></div>
            <div><label>Chiết khấu mặc định (%)</label><input type="number" value={plModal.discountDefaultPct} onChange={(e) => setPlModal({ ...plModal, discountDefaultPct: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      {itemModal && (
        <Modal title="Thêm Đơn giá theo Bảng giá & Bậc SL" small onClose={() => setItemModal(null)} footer={<><button type="button" className="btn gray sm" onClick={() => setItemModal(null)}>Hủy</button><button type="submit" form="pliForm" className="btn sm">Lưu giá SKU</button></>}>
          <form id="pliForm" onSubmit={saveItem}>
            <div style={{ marginBottom: 10 }}><label>Bảng giá</label><select value={itemModal.priceListCode} onChange={(e) => setItemModal({ ...itemModal, priceListCode: e.target.value })}>{data.priceLists.map((pl) => <option key={pl.code} value={pl.code}>{pl.code}</option>)}</select></div>
            <div style={{ marginBottom: 10 }}><label>SKU Phụ tùng</label><select value={itemModal.partSku} onChange={(e) => setItemModal({ ...itemModal, partSku: e.target.value })}>{parts.map((p) => <option key={p.sku} value={p.sku}>{p.sku} — {p.name}</option>)}</select></div>
            <div className="form-grid">
              <div><label>Đơn giá niêm yết (VNĐ) *</label><input type="number" min="1" required value={itemModal.unitPrice} onChange={(e) => setItemModal({ ...itemModal, unitPrice: e.target.value })} /></div>
              <div><label>SL tối thiểu</label><input type="number" min="1" value={itemModal.minQty} onChange={(e) => setItemModal({ ...itemModal, minQty: e.target.value })} /></div>
              <div><label>Chiết khấu (%)</label><input type="number" min="0" max="90" value={itemModal.discountPct} onChange={(e) => setItemModal({ ...itemModal, discountPct: e.target.value })} /></div>
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 3. DÒNG XE, FITMENT & CHUỖI MÃ THAY THẾ (SUPERSESSION) =====
export function FitmentSupersessionPage({ setSubbarActions, flash }) {
  const [data, setData] = useState({ vehicleModels: [], fitments: [], supersessions: [] });
  const [traceSku, setTraceSku] = useState('58101-OLD');
  const [traceResult, setTraceResult] = useState(null);
  const [supModal, setSupModal] = useState(null);

  async function load() {
    try {
      const res = await api('/api/v1/master/fitment-supersession');
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function runTrace() {
    if (!traceSku.trim()) return;
    try {
      const res = await api(`/api/v1/supersession/trace/${encodeURIComponent(traceSku.trim())}`);
      setTraceResult(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
    runTrace();
  }, []);

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Chuoi ma thay the Supersession',
              ['Mã cũ', 'Mã mới thay thế', 'Chiều', 'Lý do thay thế'],
              (data.supersessions || []).map((s) => [s.oldSku, s.newSku, s.direction, s.reason])
            )
          }
        >
          Xuất Excel Supersession
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'MA THAY THE OEM (SUPERSESSION) & FITMENT DONG XE',
              ['Mã cũ', 'Mã mới', 'Chiều', 'Lý do'],
              (data.supersessions || []).map((s) => [s.oldSku, s.newSku, s.direction, s.reason])
            )
          }
        >
          In PDF bảng
        </button>
        <button type="button" className="btn sm" onClick={() => setSupModal({ oldSku: '', newSku: '', direction: 'OneWay', reason: '' })}>
          + Khai báo Mã thay thế
        </button>
      </>
    );
  }, [data]);

  const supPag = usePagination(data.supersessions || [], 15);
  const fitPag = usePagination(data.fitments || [], 15);

  async function saveSup(e) {
    e.preventDefault();
    try {
      await api('/api/v1/master/supersessions', { method: 'POST', body: supModal });
      setSupModal(null);
      flash(true, 'Đã khai báo quy tắc mã thay thế mới.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="card">
        <div className="card-header">
          <h3 className="card-title">Bộ dò Chuỗi Mã Thay Thế OEM (Multi-Hop Supersession Chain)</h3>
        </div>
        <div className="row" style={{ marginBottom: 10 }}>
          <input style={{ maxWidth: 260 }} value={traceSku} onChange={(e) => setTraceSku(e.target.value)} placeholder="Nhập mã cũ (VD: 58101-OLD, PT-BRAKE-PAD)" />
          <button type="button" className="btn sm" onClick={runTrace}>Truy vết mã thay thế →</button>
        </div>
        {traceResult && (
          <div style={{ padding: 12, background: '#ecfdf5', border: '1px solid #a7f3d0', borderRadius: 8 }}>
            <div style={{ fontWeight: 700, marginBottom: 4 }}>
              Chuỗi nâng cấp OEM: {traceResult.chain.join('  →  ')}
            </div>
            <div className="muted">
              Mã mới nhất: <b className="mono">{traceResult.latestSku}</b> ({traceResult.latestName}) · Tồn khả dụng: <b>{traceResult.latestAvailableQty}</b> · Giá niêm yết: <b>{fmtMoney(traceResult.latestPrice)}</b>
            </div>
          </div>
        )}
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="card-header" style={{ padding: '14px 18px' }}><h3 className="card-title">Danh sách Quy tắc Mã thay thế OEM</h3></div>
        <div className="table-wrap">
          <table>
            <thead><tr><th>Mã cũ (Discontinued)</th><th>Mã mới thay thế</th><th>Chiều quy đổi</th><th>Lý do kỹ thuật</th></tr></thead>
            <tbody>
              {supPag.paged.map((s) => (
                <tr key={s.id} className="clickable" onClick={() => { setTraceSku(s.oldSku); }}>
                  <td className="mono"><b>{s.oldSku}</b></td>
                  <td className="mono" style={{ color: 'var(--brand)' }}><b>{s.newSku}</b></td>
                  <td><span className="badge info">{s.direction}</span></td>
                  <td>{s.reason}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...supPag} onPageChange={supPag.setPage} onPageSizeChange={supPag.setPageSize} />
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="card-header" style={{ padding: '14px 18px' }}><h3 className="card-title">Lắp lẫn theo Dòng xe (Vehicle Fitment)</h3></div>
        <div className="table-wrap">
          <table>
            <thead><tr><th>SKU</th><th>Dòng xe tương thích</th><th>Vị trí lắp đặt</th><th className="right">SL / Xe</th></tr></thead>
            <tbody>
              {fitPag.paged.map((f) => (
                <tr key={f.id}>
                  <td className="mono"><b>{f.partSku}</b></td>
                  <td>{f.modelLabel}</td>
                  <td>{f.positionNote}</td>
                  <td className="right tnum">{f.qtyPerVehicle}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...fitPag} onPageChange={fitPag.setPage} onPageSizeChange={fitPag.setPageSize} />
      </div>

      {supModal && (
        <Modal title="Khai báo Mã thay thế (Supersession)" small onClose={() => setSupModal(null)} footer={<><button type="button" className="btn gray sm" onClick={() => setSupModal(null)}>Hủy</button><button type="submit" form="supMForm" className="btn sm">Lưu</button></>}>
          <form id="supMForm" onSubmit={saveSup}>
            <div style={{ marginBottom: 10 }}><label>Mã phụ tùng cũ *</label><input value={supModal.oldSku} onChange={(e) => setSupModal({ ...supModal, oldSku: e.target.value.toUpperCase() })} required /></div>
            <div style={{ marginBottom: 10 }}><label>Mã thay thế mới *</label><input value={supModal.newSku} onChange={(e) => setSupModal({ ...supModal, newSku: e.target.value.toUpperCase() })} required /></div>
            <div><label>Lý do kỹ thuật</label><input value={supModal.reason} onChange={(e) => setSupModal({ ...supModal, reason: e.target.value })} /></div>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 4. CẤU HÌNH ĐVT, LÝ DO KIỂM KÊ & NHÀ XE =====
export function ReferenceConfigPage({ setSubbarActions, flash }) {
  const [data, setData] = useState({ units: [], reasons: [], carriers: [] });
  const [tab, setTab] = useState('units');

  async function load() {
    try {
      const res = await api('/api/v1/master/reference-config');
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, []);

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Cau hinh DVT Ly do va Nha xe',
              ['Loại', 'Mã', 'Tên', 'Thông số'],
              [
                ...(data.units || []).map((u) => ['ĐVT', u.code, u.name, `1 = ${u.conversionFactor} ${u.baseUnitCode}`]),
                ...(data.reasons || []).map((r) => ['Lý do ĐC', r.code, r.name, `TK ${r.accountCode}`]),
                ...(data.carriers || []).map((c) => ['Nhà xe', c.code, c.name, `${c.avgTransitDays}d`]),
              ]
            )
          }
        >
          Xuất Excel cấu hình
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'DANH MUC DON VI TINH, LY DO DIEU CHINH & NHA XE',
              ['Phân loại', 'Mã', 'Tên', 'Tham số kế toán / Vận tải'],
              [
                ...(data.units || []).map((u) => ['ĐVT', u.code, u.name, `Quy đổi: ${u.conversionFactor} ${u.baseUnitCode}`]),
                ...(data.reasons || []).map((r) => ['Lý do TT200', r.code, r.name, `TK ${r.accountCode}`]),
                ...(data.carriers || []).map((c) => ['Nhà xe B2B', c.code, c.name, `${c.avgTransitDays} ngày`]),
              ]
            )
          }
        >
          In PDF cấu hình
        </button>
      </>
    );
  }, [data]);

  return (
    <>
      <div className="row" style={{ marginBottom: 12 }}>
        <button type="button" className={`btn sm ${tab === 'units' ? '' : 'ghost'}`} onClick={() => setTab('units')}>Đơn vị tính quy đổi ({(data.units || []).length})</button>
        <button type="button" className={`btn sm ${tab === 'reasons' ? '' : 'ghost'}`} onClick={() => setTab('reasons')}>Lý do Điều chỉnh TT200 ({(data.reasons || []).length})</button>
        <button type="button" className={`btn sm ${tab === 'carriers' ? '' : 'ghost'}`} onClick={() => setTab('carriers')}>Nhà xe / Vận chuyển B2B ({(data.carriers || []).length})</button>
      </div>

      {tab === 'units' && (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Mã ĐVT</th><th>Tên ĐVT</th><th>ĐVT Gốc</th><th className="right">Hệ số quy đổi</th><th>Mô tả</th></tr></thead>
              <tbody>
                {(data.units || []).map((u) => (
                  <tr key={u.id}><td className="mono"><b>{u.code}</b></td><td>{u.name}</td><td className="mono">{u.baseUnitCode}</td><td className="right tnum"><b>{u.conversionFactor}</b></td><td>{u.description}</td></tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'reasons' && (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Mã lý do</th><th>Diễn giải kiểm kê / điều chỉnh</th><th>TK Hạch toán TT200</th><th className="right">Ngưỡng tự duyệt</th><th>Phê duyệt 2 cấp</th></tr></thead>
              <tbody>
                {(data.reasons || []).map((r) => (
                  <tr key={r.id}><td className="mono"><b>{r.code}</b></td><td>{r.name}</td><td className="mono"><b>TK {r.accountCode}</b></td><td className="right tnum">{fmtMoney(r.maxAutoValue)}</td><td>{r.requiresApproval ? 'Bắt buộc' : 'Tự động'}</td></tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'carriers' && (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Mã Nhà xe</th><th>Tên đơn vị vận chuyển</th><th>Hotline</th><th className="right">Thời gian giao</th><th>Thu hộ COD</th></tr></thead>
              <tbody>
                {(data.carriers || []).map((c) => (
                  <tr key={c.id}><td className="mono"><b>{c.code}</b></td><td>{c.name}</td><td className="mono">{c.contactPhone || '—'}</td><td className="right tnum">{c.avgTransitDays} ngày</td><td>{c.codSupported ? 'Có COD' : 'Không'}</td></tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </>
  );
}
