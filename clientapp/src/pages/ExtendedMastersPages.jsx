import React, { useEffect, useRef, useState } from 'react';
import { api, exportCurrentTable, fmtDate, fmtDT, fmtMoney } from '../api';
import { Modal, PaginationBar, usePagination, rd } from '../components/UiComponents';
import './parts-reference-presentation.css';
import { EMPTY_LINKS, interpretTrace, modelReference, readFitmentCatalog, recordedDirection, recordedQty, recordedText, tracePath, traceSkuInput } from './parts-fitment-reference-model.mjs';
import './parts-fitment-reference.css';

const VI_STATUS = {
  Good: ['Hàng đạt chuẩn', 'success'],
  Quarantine: ['Khu cách ly hàng lỗi', 'danger'],
  Active: ['Đang lưu kho', 'success'],
  RechargeDue: ['Cần sạc bảo dưỡng (> 60 ngày)', 'danger'],
  Expired: ['Hết hạn sử dụng', 'danger'],
  Depleted: ['Đã xuất hết', 'secondary'],
};

const VI_CHANNEL = {
  Dealer_B2B: 'Bán sỉ đại lý',
  Workshop_Retail: 'Xưởng dịch vụ',
  Warranty: 'Bảo hành hãng',
};

const VI_DIRECTION = {
  OneWay: 'Một chiều (mã cũ → mã mới)',
  TwoWay: 'Hai chiều (lắp lẫn tương đương)',
  Interchangeable: 'Lắp lẫn tương đương',
};

function viStatusLabel(code) {
  return VI_STATUS[code]?.[0] || code || '—';
}

function ViStatusBadge({ status }) {
  const [label, cls] = VI_STATUS[status] || [status || '—', 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
}

// ===== 1. TỒN KHO CHI TIẾT THEO KHO – KỆ LƯU KHO – LÔ & PIN =====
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
    if (tab === 'lots') {
      setSubbarActions(
        <>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'xlsx',
                'Danh sach Lo va Bao duong Pin',
                ['Số lô', 'Phiếu nhập kho', 'Mã phụ tùng', 'Tên phụ tùng', 'Ngày sản xuất', 'Hạn sử dụng', 'Lần sạc gần nhất', 'Trạng thái'],
                (data.lots || []).map((l) => [
                  l.lotNo,
                  l.grnNo || '',
                  l.partSku,
                  l.partName,
                  fmtDate(l.manufacturedDate),
                  l.expiryDate ? fmtDate(l.expiryDate) : 'Không hạn sử dụng',
                  l.lastChargeDate ? `${fmtDate(l.lastChargeDate)} (${l.daysSinceCharge} ngày trước)` : '—',
                  viStatusLabel(l.status),
                ])
              )
            }
          >
            Xuất Excel danh sách lô
          </button>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'pdf',
                'DANH SACH LO HANG, HAN SU DUNG & BAO DUONG PIN',
                ['Số lô', 'Mã phụ tùng', 'Tên phụ tùng', 'Hạn sử dụng', 'Lần sạc cuối', 'Trạng thái'],
                (data.lots || []).map((l) => [
                  l.lotNo,
                  l.partSku,
                  l.partName,
                  l.expiryDate ? fmtDate(l.expiryDate) : 'Không HSD',
                  l.lastChargeDate ? `${fmtDate(l.lastChargeDate)} (${l.daysSinceCharge} ngày)` : '—',
                  viStatusLabel(l.status),
                ])
              )
            }
          >
            In PDF danh sách lô
          </button>
        </>
      );
      return;
    }

    if (tab === 'transfers') {
      setSubbarActions(
        <>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'xlsx',
                'Nhat ky chuyen ke noi bo',
                ['Mã phiếu chuyển', 'Thời gian', 'Mã phụ tùng', 'Kho', 'Từ kệ', 'Đến kệ', 'Số lượng', 'Lý do'],
                (data.recentBinTransfers || []).map((t) => [t.transferNo, fmtDT(t.executedAt), t.partSku, t.warehouseCode, t.fromBinCode, t.toBinCode, t.qty, t.reason || ''])
              )
            }
          >
            Xuất Excel chuyển kệ
          </button>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'pdf',
                'NHAT KY CHUYEN KE NOI BO',
                ['Mã chuyển', 'Thời gian', 'Mã phụ tùng', 'Kho', 'Kệ nguồn → đích', 'SL', 'Lý do'],
                (data.recentBinTransfers || []).map((t) => [t.transferNo, fmtDT(t.executedAt), t.partSku, t.warehouseCode, `${t.fromBinCode} → ${t.toBinCode}`, t.qty, t.reason || '—'])
              )
            }
          >
            In PDF chuyển kệ
          </button>
        </>
      );
      return;
    }

    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Ton kho theo Ke luu kho va Lo',
              ['Mã phụ tùng', 'Tên phụ tùng', 'Kho', 'Vị trí kệ', 'Số lô', 'Tình trạng', 'Tồn kho', 'Giữ chỗ', 'Khả dụng', 'Giá trị vốn'],
              (data.balances || []).map((b) => [b.partSku, b.partName, b.warehouseCode, b.binCode, b.lotNo, viStatusLabel(b.stockCondition), b.qtyOnHand, b.qtyReserved, b.qtyAvailable, b.costValue])
            )
          }
        >
          Xuất Excel tồn kệ &amp; lô
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'TON KHO CHI TIET THEO KHO - VI TRI KE - SO LO',
              ['Mã phụ tùng', 'Kho', 'Vị trí kệ', 'Số lô', 'Tình trạng', 'Tồn', 'Khả dụng'],
              (data.balances || []).map((b) => [b.partSku, b.warehouseCode, b.binCode, b.lotNo, viStatusLabel(b.stockCondition), b.qtyOnHand, b.qtyAvailable])
            )
          }
        >
          In PDF tồn kệ &amp; lô
        </button>
      </>
    );
  }, [data, tab]);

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
          <div className="kpi-label">Số vị trí kệ / lô đang lưu</div>
          <div className="kpi-val">{(data.balances || []).length} vị trí</div>
          <div className="kpi-sub">Phân tách hàng đạt chuẩn và khu cách ly lỗi</div>
        </div>
        <div className="kpi">
          <div className="kpi-label">Hàng lỗi đang cách ly (Q1-01)</div>
          <div className="kpi-val" style={{ color: 'var(--warn)' }}>{data.quarantineUnits} đơn vị</div>
          <div className="kpi-sub">Tách riêng khỏi tồn kho khả dụng</div>
        </div>
        <div className="kpi" onClick={() => setTab('lots')}>
          <div className="kpi-label">Cảnh báo sạc bảo dưỡng pin (&gt; 60 ngày)</div>
          <div className="kpi-val" style={{ color: data.rechargeDueCount > 0 ? 'var(--err)' : 'var(--ok)' }}>{data.rechargeDueCount} lô đến hạn</div>
          <div className="kpi-sub">Ắc quy và pin xe điện 12V / 48V</div>
        </div>
      </div>

      <div className="row" style={{ marginBottom: 12 }}>
        <button type="button" className={`btn sm ${tab === 'balances' ? '' : 'ghost'}`} onClick={() => setTab('balances')}>
          Tồn kho theo vị trí kệ ({(data.balances || []).length})
        </button>
        <button type="button" className={`btn sm ${tab === 'lots' ? '' : 'ghost'}`} onClick={() => setTab('lots')}>
          Lô hàng, hạn sử dụng &amp; pin ({(data.lots || []).length})
        </button>
        <button type="button" className={`btn sm ${tab === 'transfers' ? '' : 'ghost'}`} onClick={() => setTab('transfers')}>
          Nhật ký chuyển kệ ({(data.recentBinTransfers || []).length})
        </button>
      </div>

      {tab === 'balances' && (
        <>
          <div className="filter-bar">
            <div className="f-item">
              <label>Tìm mã phụ tùng / vị trí kệ / số lô</label>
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
            <div className="f-item" style={{ maxWidth: 200 }}>
              <label>Tình trạng hàng</label>
              <select value={condFilter} onChange={(e) => setCondFilter(e.target.value)}>
                <option value="">Tất cả</option>
                <option value="Good">Hàng đạt chuẩn</option>
                <option value="Quarantine">Khu cách ly hàng lỗi</option>
              </select>
            </div>
            <button type="button" className="btn sm" onClick={load}>Tìm / Lọc</button>
          </div>

          <div className="card" style={{ padding: 0 }}>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Mã &amp; tên phụ tùng</th>
                    <th>Kho</th>
                    <th>Vị trí kệ</th>
                    <th>Số lô</th>
                    <th>Tình trạng</th>
                    <th className="right">Khả dụng / Tồn</th>
                    <th className="right">Giá trị vốn</th>
                    <th className="right">Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {balPag.paged.map((b) => (
                    <tr key={b.id} {...rd(b)}>
                      <td><b className="mono">{b.partSku}</b><div className="muted">{b.partName}</div></td>
                      <td className="mono">{b.warehouseCode}</td>
                      <td className="mono"><b>{b.binCode}</b></td>
                      <td className="mono">{b.lotNo}</td>
                      <td><ViStatusBadge status={b.stockCondition} /></td>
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
                  <th>Số lô / Phiếu nhập</th>
                  <th>Mã &amp; tên phụ tùng</th>
                  <th>Ngày sản xuất / Hạn sử dụng</th>
                  <th>Lần sạc gần nhất</th>
                  <th>Trạng thái</th>
                  <th className="right">Bảo dưỡng pin</th>
                </tr>
              </thead>
              <tbody>
                {lotPag.paged.map((l) => (
                  <tr key={l.id} {...rd(l)}>
                    <td className="mono"><b>{l.lotNo}</b><div className="muted">{l.grnNo || '—'}</div></td>
                    <td><b className="mono">{l.partSku}</b><div className="muted">{l.partName}</div></td>
                    <td className="mono">{fmtDate(l.manufacturedDate)} → {l.expiryDate ? fmtDate(l.expiryDate) : 'Không hạn sử dụng'}</td>
                    <td className="mono">{l.lastChargeDate ? `${fmtDate(l.lastChargeDate)} (${l.daysSinceCharge} ngày trước)` : '—'}</td>
                    <td><ViStatusBadge status={l.status} /></td>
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
                <tr>
                  <th>Mã phiếu chuyển</th>
                  <th>Thời gian</th>
                  <th>Mã phụ tùng</th>
                  <th>Kho</th>
                  <th>Kệ nguồn → Kệ đích</th>
                  <th className="right">Số lượng</th>
                  <th>Lý do</th>
                </tr>
              </thead>
              <tbody>
                {(data.recentBinTransfers || []).map((t) => (
                  <tr key={t.id} {...rd(t)}>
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
          title={`Chuyển vị trí kệ nội bộ — ${transferModal.partSku}`}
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
              <div><label>Từ vị trí kệ</label><input value={transferModal.fromBinCode} readOnly /></div>
              <div><label>Đến vị trí kệ đích *</label><input value={transferModal.toBinCode} onChange={(e) => setTransferModal({ ...transferModal, toBinCode: e.target.value.toUpperCase() })} required /></div>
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
              'Bang gia va Chinh sach Chiet khau',
              ['Bảng giá', 'Mã phụ tùng', 'Tên phụ tùng', 'SL tối thiểu', 'Đơn giá niêm yết', 'Chiết khấu (%)', 'Giá thực tính', 'Giá vốn bình quân'],
              (data.items || []).map((i) => [i.priceListCode, i.partSku, i.partName, i.minQty, i.unitPrice, i.discountPct, i.netPrice, i.costPrice])
            )
          }
        >
          Xuất Excel bảng giá
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'CHINH SACH BANG GIA & CHIET KHAU BAN SI DAI LY',
              ['Bảng giá', 'Mã phụ tùng', 'SL tối thiểu', 'Đơn giá', 'Chiết khấu', 'Giá thực tính', 'Cảnh báo vốn'],
              (data.items || []).map((i) => [i.priceListCode, i.partSku, i.minQty, fmtMoney(i.unitPrice), `${i.discountPct}%`, fmtMoney(i.netPrice), i.belowCostWarning ? 'Dưới giá vốn' : 'Đạt'])
            )
          }
        >
          In PDF bảng giá
        </button>
        <button type="button" className="btn ghost sm" onClick={() => setItemModal({ priceListCode: data.priceLists[0]?.code || 'PL-DEALER-TIER1', partSku: parts[0]?.sku || 'PT-OIL-5W30', minQty: 10, unitPrice: parts[0]?.price || 250000, discountPct: 12 })}>
          + Thêm đơn giá bậc thang
        </button>
        <button type="button" className="btn sm" onClick={() => setPlModal({ code: '', name: '', channel: 'Dealer_B2B', discountDefaultPct: 10, isActive: true })}>
          + Tạo bảng giá mới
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
      flash(true, r.belowCostWarning ? 'Đã lưu — CẢNH BÁO: Giá thực tính đang thấp hơn giá vốn bình quân!' : 'Đã lưu đơn giá bậc thang.');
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
            <div className="kpi-label"><span className="mono">{pl.code}</span> · {VI_CHANNEL[pl.channel] || pl.channel}</div>
            <div className="kpi-val" style={{ fontSize: 16 }}>{pl.name}</div>
            <div className="kpi-sub">Chiết khấu chuẩn: <b>{pl.discountDefaultPct}%</b> · {pl.isActive ? 'Đang áp dụng' : 'Ngưng áp dụng'}</div>
          </div>
        ))}
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Bảng giá</th>
                <th>Mã &amp; tên phụ tùng</th>
                <th className="right">SL tối thiểu</th>
                <th className="right">Giá niêm yết</th>
                <th className="right">Chiết khấu</th>
                <th className="right">Giá thực tính</th>
                <th className="right">Giá vốn bình quân</th>
                <th>Kiểm soát biên lợi nhuận</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((i) => (
                <tr key={i.id} {...rd(i)}>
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
        <Modal title="Tạo bảng giá mới" small onClose={() => setPlModal(null)} footer={<><button type="button" className="btn gray sm" onClick={() => setPlModal(null)}>Hủy</button><button type="submit" form="plForm" className="btn sm">Lưu</button></>}>
          <form id="plForm" onSubmit={savePl}>
            <div style={{ marginBottom: 10 }}><label>Mã bảng giá *</label><input value={plModal.code} onChange={(e) => setPlModal({ ...plModal, code: e.target.value.toUpperCase() })} required /></div>
            <div style={{ marginBottom: 10 }}><label>Tên bảng giá *</label><input value={plModal.name} onChange={(e) => setPlModal({ ...plModal, name: e.target.value })} required /></div>
            <div style={{ marginBottom: 10 }}>
              <label>Kênh áp dụng</label>
              <select value={plModal.channel} onChange={(e) => setPlModal({ ...plModal, channel: e.target.value })}>
                <option value="Dealer_B2B">Bán sỉ đại lý</option>
                <option value="Workshop_Retail">Xưởng dịch vụ</option>
                <option value="Warranty">Bảo hành hãng</option>
              </select>
            </div>
            <div><label>Chiết khấu mặc định (%)</label><input type="number" value={plModal.discountDefaultPct} onChange={(e) => setPlModal({ ...plModal, discountDefaultPct: e.target.value })} /></div>
          </form>
        </Modal>
      )}

      {itemModal && (
        <Modal title="Thêm đơn giá theo bảng giá & bậc số lượng" small onClose={() => setItemModal(null)} footer={<><button type="button" className="btn gray sm" onClick={() => setItemModal(null)}>Hủy</button><button type="submit" form="pliForm" className="btn sm">Lưu đơn giá</button></>}>
          <form id="pliForm" onSubmit={saveItem}>
            <div style={{ marginBottom: 10 }}><label>Bảng giá</label><select value={itemModal.priceListCode || ''} onChange={(e) => setItemModal({ ...itemModal, priceListCode: e.target.value })}><option value="">-- Chọn bảng giá --</option>{data.priceLists.map((pl) => <option key={pl.code} value={pl.code}>{pl.code}</option>)}</select></div>
            <div style={{ marginBottom: 10 }}><label>Mã phụ tùng</label><select value={itemModal.partSku || ''} onChange={(e) => setItemModal({ ...itemModal, partSku: e.target.value })}><option value="">-- Chọn phụ tùng --</option>{parts.map((p) => <option key={p.sku} value={p.sku}>{p.sku} — {p.name}</option>)}</select></div>
            <div className="form-grid">
              <div><label>Đơn giá niêm yết (đ) *</label><input type="number" min="1" required value={itemModal.unitPrice} onChange={(e) => setItemModal({ ...itemModal, unitPrice: e.target.value })} /></div>
              <div><label>Số lượng tối thiểu</label><input type="number" min="1" value={itemModal.minQty} onChange={(e) => setItemModal({ ...itemModal, minQty: e.target.value })} /></div>
              <div><label>Chiết khấu (%)</label><input type="number" min="0" max="90" value={itemModal.discountPct} onChange={(e) => setItemModal({ ...itemModal, discountPct: e.target.value })} /></div>
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 3. DÒNG XE TƯƠNG THÍCH & MÃ PHỤ TÙNG THAY THẾ =====
export function FitmentSupersessionPage({ setSubbarActions, flash }) {
  const [data, setData] = useState(EMPTY_LINKS);
  const [listState, setListState] = useState('loading');
  const [traceSku, setTraceSku] = useState('');
  const [traceResult, setTraceResult] = useState({ kind: 'IDLE', path: [] });
  const [supModal, setSupModal] = useState(null);
  const listRequest = useRef({ generation: 0, controller: null });
  const traceRequest = useRef({ generation: 0, controller: null });

  function invalidateTrace() {
    traceRequest.current.controller?.abort();
    traceRequest.current = { generation: traceRequest.current.generation + 1, controller: null };
    setTraceResult({ kind: 'IDLE', path: [] });
  }

  function selectTraceSku(value) {
    invalidateTrace();
    setTraceSku(value);
  }

  async function load() {
    listRequest.current.controller?.abort();
    const generation = listRequest.current.generation + 1;
    const controller = new AbortController();
    listRequest.current = { generation, controller };
    invalidateTrace();
    setListState('loading');
    setData(EMPTY_LINKS());
    try {
      const res = await api('/api/v1/master/fitment-supersession', { fitmentReadOnce: true, signal: controller.signal });
      if (controller.signal.aborted || listRequest.current.generation !== generation) return;
      const catalog = readFitmentCatalog(res);
      if (!catalog) {
        setListState('held');
        return;
      }
      setData(catalog);
      setListState('ready');
    } catch (e) {
      if (controller.signal.aborted || listRequest.current.generation !== generation) return;
      setListState('error');
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function runTrace(e) {
    e?.preventDefault();
    const input = traceSkuInput(traceSku);
    const path = tracePath(input);
    if (listState !== 'ready' || !path) return;
    traceRequest.current.controller?.abort();
    const generation = traceRequest.current.generation + 1;
    const controller = new AbortController();
    traceRequest.current = { generation, controller };
    setTraceResult({ kind: 'LOADING', input, path: [] });
    try {
      const res = await api(path, { fitmentReadOnce: true, signal: controller.signal });
      if (controller.signal.aborted || traceRequest.current.generation !== generation) return;
      setTraceResult(interpretTrace(input, res, data.supersessions));
    } catch (e) {
      if (controller.signal.aborted || traceRequest.current.generation !== generation) return;
      setTraceResult({ kind: 'ERROR', input, path: [] });
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
    return () => {
      listRequest.current.controller?.abort();
      traceRequest.current.controller?.abort();
      listRequest.current.generation += 1;
      traceRequest.current.generation += 1;
    };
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
              'Chuoi ma phu tung thay the',
              ['Mã phụ tùng cũ', 'Mã phụ tùng thay thế mới', 'Chiều quy đổi', 'Lý do thay thế'],
              (data.supersessions || []).map((s) => [s.oldSku, s.newSku, VI_DIRECTION[s.direction] || s.direction, s.reason])
            )
          }
        >
          Xuất Excel mã thay thế
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'DANH SACH MA PHU TUNG THAY THE & TUONG THICH DONG XE',
              ['Mã cũ', 'Mã mới', 'Chiều quy đổi', 'Lý do kỹ thuật'],
              (data.supersessions || []).map((s) => [s.oldSku, s.newSku, VI_DIRECTION[s.direction] || s.direction, s.reason])
            )
          }
        >
          In PDF mã thay thế
        </button>
        <button type="button" className="btn sm" onClick={() => setSupModal({ oldSku: '', newSku: '', direction: 'OneWay', reason: '' })}>
          + Khai báo mã thay thế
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
      flash(true, 'Đã khai báo quy tắc mã phụ tùng thay thế mới.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  const traceStatus = {
    IDLE: 'Chưa tra cứu mã nào.',
    LOADING: 'Đang đọc chuỗi mã được ghi nhận…',
    ERROR: 'Không đọc được kết quả. Thử lại theo đúng mã đã chọn.',
    NO_PATH: 'Không có bước thay thế trong phản hồi. Chưa xác nhận mã tồn tại trong danh mục.',
    MALFORMED: 'Phản hồi không khớp mã hoặc cấu trúc yêu cầu. Không hiển thị chuỗi.',
    BRANCH: `Có nhiều mã đích đã ghi cho ${traceResult.branchCode || 'mã này'} (${traceResult.candidateCount || 0} nhánh). Chưa thể chọn mã thay thế.`,
    CYCLE: 'Phát hiện liên kết vòng trong danh sách đã ghi. Chưa thể xác định chuỗi.',
    TRUNCATED: 'Phản hồi đã đến giới hạn 10 bước. Chưa xác định đầy đủ chuỗi.',
    UNCONFIRMED_LINK: 'Chuỗi phản hồi chưa khớp đầy đủ danh sách quy tắc đã đọc.',
    RECORDED_PATH: 'Chuỗi phản hồi khớp các liên kết ghi nhận đã đọc.',
  };
  const listMessage = {
    loading: 'Đang đọc danh sách liên kết…',
    held: 'Phản hồi danh sách không đầy đủ hoặc không nhất quán. Chưa hiển thị dữ liệu.',
    error: 'Không đọc được danh sách. Bấm Đọc lại để thử lại.',
    ready: 'Danh sách liên kết được trả về từ hệ thống.',
  };
  const traceReady = listState === 'ready' && !!tracePath(traceSku) && traceResult.kind !== 'LOADING';
  const hasRules = listState === 'ready' && data.supersessions.length > 0;
  const hasFitments = listState === 'ready' && data.fitments.length > 0;

  return (
    <>
      <section className="parts-fitment-workspace" data-testid="parts-fitment-workspace">
        <header className="parts-fitment-heading">
          <div>
            <p className="parts-fitment-eyebrow">Danh mục phụ tùng · liên kết nguồn</p>
            <h3>Dòng xe và mã thay thế</h3>
            <p>Tra mã đã ghi nhận, đối chiếu quy tắc và dòng xe trong cùng không gian làm việc.</p>
          </div>
          <button type="button" className="btn ghost" onClick={load} disabled={listState === 'loading'}>Đọc lại danh sách</button>
        </header>

        <div className="parts-fitment-ledger" role="status" data-testid="fitment-list-state" data-state={listState}>
          <span>{listMessage[listState]}</span>
          {listState === 'ready' && <span><strong>{data.supersessions.length}</strong> quy tắc mã · <strong>{data.fitments.length}</strong> liên kết dòng xe</span>}
        </div>

        <div className="parts-fitment-trace">
          <h4>Tra chuỗi mã thay thế</h4>
          <form className="parts-fitment-search" onSubmit={runTrace}>
            <label htmlFor="parts-fitment-sku">Mã phụ tùng cần tra
              <input id="parts-fitment-sku" data-testid="fitment-trace-sku" value={traceSku} maxLength={200}
                onChange={(e) => selectTraceSku(e.target.value)} placeholder="Nhập đúng mã hoặc chọn từ danh sách" />
            </label>
            <button type="submit" className="btn" disabled={!traceReady}>Tra cứu mã</button>
            <button type="button" className="btn ghost" disabled={!traceSku} onClick={() => selectTraceSku('')}>Xóa lựa chọn</button>
          </form>
          <div className="parts-fitment-trace-result" data-testid="fitment-trace-result" data-state={traceResult.kind} aria-live="polite">
            <strong>{traceStatus[traceResult.kind]}</strong>
            {traceResult.input && <span className="parts-fitment-result-input">Mã đã chọn: {traceResult.input}</span>}
            {!!traceResult.path.length && (
              <ol aria-label="Chuỗi mã do hệ thống trả về" className="parts-fitment-chain" data-testid="fitment-trace-chain">
                {traceResult.path.map((sku, index) => <li key={index}>{sku}</li>)}
              </ol>
            )}
            <p>Chuỗi chỉ phản ánh liên kết được ghi nhận, không xác nhận mã mới nhất, khả năng lắp đặt, giá hay tồn kho khả dụng.</p>
          </div>
        </div>

        <div className="parts-fitment-tables">
          <article className="parts-fitment-table-card" data-testid="fitment-rules-panel">
            <header><h4>Quy tắc mã thay thế đã ghi</h4><span>{listState === 'ready' ? data.supersessions.length + ' bản ghi' : 'Chưa có kết quả đọc'}</span></header>
            {listState !== 'ready' ? <p className="parts-fitment-empty">{listMessage[listState]}</p> : !hasRules ? <p className="parts-fitment-empty">Không có quy tắc trong phản hồi.</p> : (
              <>
                <div className="table-wrap" tabIndex={0} aria-label="Cuộn bảng quy tắc mã thay thế">
                  <table aria-label="Quy tắc mã thay thế">
                    <thead><tr><th scope="col">Mã nguồn</th><th scope="col">Mã đích</th><th scope="col">Hướng ghi</th><th scope="col">Lý do ghi</th><th scope="col">Chọn mã</th></tr></thead>
                    <tbody>
                      {supPag.paged.map((s) => (
                        <tr key={s.id} {...rd(s, () => selectTraceSku(s.oldSku))} data-selected={traceSku === s.oldSku ? 'true' : 'false'}>
                          <td className="mono"><b>{s.oldSku}</b></td>
                          <td className="mono"><b>{s.newSku}</b></td>
                          <td>{recordedDirection(s.direction)}</td>
                          <td>{recordedText(s.reason)}</td>
                          <td><button type="button" className="btn ghost" aria-label={'Chọn mã ' + s.oldSku} onClick={() => selectTraceSku(s.oldSku)}>Chọn mã</button></td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                <PaginationBar {...supPag} onPageChange={supPag.setPage} onPageSizeChange={supPag.setPageSize} />
              </>
            )}
          </article>

          <article className="parts-fitment-table-card" data-testid="fitment-models-panel">
            <header><h4>Liên kết dòng xe đã ghi</h4><span>{listState === 'ready' ? data.fitments.length + ' bản ghi' : 'Chưa có kết quả đọc'}</span></header>
            {listState !== 'ready' ? <p className="parts-fitment-empty">{listMessage[listState]}</p> : !hasFitments ? <p className="parts-fitment-empty">Không có liên kết dòng xe trong phản hồi.</p> : (
              <>
                <div className="table-wrap" tabIndex={0} aria-label="Cuộn bảng liên kết dòng xe">
                  <table aria-label="Liên kết dòng xe đã ghi">
                    <thead><tr><th scope="col">Mã phụ tùng</th><th scope="col">Dòng xe lưu</th><th scope="col">Vị trí lưu</th><th scope="col" className="right">SL/xe ghi nhận</th></tr></thead>
                    <tbody>
                      {fitPag.paged.map((f) => (
                        <tr key={f.id} {...rd(f)}>
                          <td className="mono"><b>{f.partSku}</b></td>
                          <td>{recordedText(f.modelLabel)}<small>{modelReference(f, data.vehicleModels) !== null ? 'Khớp ID dòng xe trong danh sách' : 'Chưa khớp ID dòng xe'}</small></td>
                          <td>{recordedText(f.positionNote)}</td>
                          <td className="right tnum">{recordedQty(f.qtyPerVehicle)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                <PaginationBar {...fitPag} onPageChange={fitPag.setPage} onPageSizeChange={fitPag.setPageSize} />
              </>
            )}
          </article>
        </div>
      </section>


      {supModal && (
        <Modal title="Khai báo mã phụ tùng thay thế" small onClose={() => setSupModal(null)} footer={<><button type="button" className="btn gray sm" onClick={() => setSupModal(null)}>Hủy</button><button type="submit" form="supMForm" className="btn sm">Lưu</button></>}>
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

// ===== 4. CẤU HÌNH ĐƠN VỊ TÍNH, LÝ DO KIỂM KÊ & NHÀ XE =====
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
    if (tab === 'reasons') {
      setSubbarActions(
        <>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'xlsx',
                'Ly do dieu chinh va kiem ke TT200',
                ['Mã lý do', 'Diễn giải kiểm kê / điều chỉnh', 'Tài khoản hạch toán TT200', 'Ngưỡng tự duyệt (đ)', 'Phê duyệt 2 cấp'],
                (data.reasons || []).map((r) => [r.code, r.name, `TK ${r.accountCode}`, r.maxAutoValue, r.requiresApproval ? 'Bắt buộc' : 'Tự động'])
              )
            }
          >
            Xuất Excel lý do điều chỉnh
          </button>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'pdf',
                'DANH MUC LY DO DIEU CHINH & KIEM KE (TT200)',
                ['Mã lý do', 'Diễn giải', 'Tài khoản TT200', 'Ngưỡng tự duyệt', 'Phê duyệt'],
                (data.reasons || []).map((r) => [r.code, r.name, `TK ${r.accountCode}`, fmtMoney(r.maxAutoValue), r.requiresApproval ? 'Bắt buộc' : 'Tự động'])
              )
            }
          >
            In PDF lý do điều chỉnh
          </button>
        </>
      );
      return;
    }

    if (tab === 'carriers') {
      setSubbarActions(
        <>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'xlsx',
                'Danh muc Nha xe va Van chuyen dai ly',
                ['Mã nhà xe', 'Tên đơn vị vận chuyển', 'Đường dây nóng', 'Thời gian giao (ngày)', 'Thu hộ tiền mặt'],
                (data.carriers || []).map((c) => [c.code, c.name, c.contactPhone || '', c.avgTransitDays, c.codSupported ? 'Có thu hộ' : 'Không'])
              )
            }
          >
            Xuất Excel nhà xe
          </button>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'pdf',
                'DANH MUC NHA XE & DON VI VAN CHUYEN DAI LY',
                ['Mã nhà xe', 'Đơn vị vận chuyển', 'Đường dây nóng', 'Thời gian giao', 'Thu hộ'],
                (data.carriers || []).map((c) => [c.code, c.name, c.contactPhone || '—', `${c.avgTransitDays} ngày`, c.codSupported ? 'Có thu hộ' : 'Không'])
              )
            }
          >
            In PDF nhà xe
          </button>
        </>
      );
      return;
    }

    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Danh muc Don vi tinh quy doi',
              ['Mã đơn vị tính', 'Tên đơn vị tính', 'Đơn vị gốc', 'Hệ số quy đổi', 'Mô tả'],
              (data.units || []).map((u) => [u.code, u.name, u.baseUnitCode, u.conversionFactor, u.description || ''])
            )
          }
        >
          Xuất Excel đơn vị tính
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'DANH MUC DON VI TINH QUY DOI',
              ['Mã ĐVT', 'Tên ĐVT', 'Đơn vị gốc', 'Hệ số quy đổi', 'Mô tả'],
              (data.units || []).map((u) => [u.code, u.name, u.baseUnitCode, u.conversionFactor, u.description || '—'])
            )
          }
        >
          In PDF đơn vị tính
        </button>
      </>
    );
  }, [data, tab]);

  return (
    <>
      <div className={tab === "units" || tab === "reasons" ? "row parts-reference-tabs" : "row"} style={{ marginBottom: 12 }}>
        <button type="button" className={`btn sm ${tab === 'units' ? '' : 'ghost'}`} onClick={() => setTab('units')}>
          Đơn vị tính quy đổi ({(data.units || []).length})
        </button>
        <button type="button" className={`btn sm ${tab === 'reasons' ? '' : 'ghost'}`} onClick={() => setTab('reasons')}>
          Lý do điều chỉnh Thông tư 200 ({(data.reasons || []).length})
        </button>
        <button type="button" className={`btn sm ${tab === 'carriers' ? '' : 'ghost'}`} onClick={() => setTab('carriers')}>
          Nhà xe / Vận chuyển đại lý ({(data.carriers || []).length})
        </button>
      </div>

      {tab === 'units' && (
        <div className="card parts-reference-card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã đơn vị tính</th>
                  <th>Tên đơn vị tính</th>
                  <th>Đơn vị gốc</th>
                  <th className="right">Hệ số quy đổi</th>
                  <th>Mô tả</th>
                </tr>
              </thead>
              <tbody>
                {(data.units || []).map((u) => (
                  <tr key={u.id} {...rd(u)}>
                    <td className="mono"><b>{u.code}</b></td>
                    <td>{u.name}</td>
                    <td className="mono">{u.baseUnitCode}</td>
                    <td className="right tnum"><b>{u.conversionFactor}</b></td>
                    <td>{u.description}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'reasons' && (
        <div className="card parts-reference-card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã lý do</th>
                  <th>Diễn giải kiểm kê / điều chỉnh</th>
                  <th>Tài khoản hạch toán TT200</th>
                  <th className="right">Ngưỡng tự duyệt</th>
                  <th>Phê duyệt 2 cấp</th>
                </tr>
              </thead>
              <tbody>
                {(data.reasons || []).map((r) => (
                  <tr key={r.id} {...rd(r)}>
                    <td className="mono"><b>{r.code}</b></td>
                    <td>{r.name}</td>
                    <td className="mono"><b>TK {r.accountCode}</b></td>
                    <td className="right tnum">{fmtMoney(r.maxAutoValue)}</td>
                    <td>{r.requiresApproval ? 'Bắt buộc' : 'Tự động'}</td>
                  </tr>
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
              <thead>
                <tr>
                  <th>Mã nhà xe</th>
                  <th>Tên đơn vị vận chuyển</th>
                  <th>Đường dây nóng</th>
                  <th className="right">Thời gian giao</th>
                  <th>Thu hộ tiền mặt</th>
                </tr>
              </thead>
              <tbody>
                {(data.carriers || []).map((c) => (
                  <tr key={c.id} {...rd(c)}>
                    <td className="mono"><b>{c.code}</b></td>
                    <td>{c.name}</td>
                    <td className="mono">{c.contactPhone || '—'}</td>
                    <td className="right tnum">{c.avgTransitDays} ngày</td>
                    <td>{c.codSupported ? 'Có thu hộ' : 'Không'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </>
  );
}
