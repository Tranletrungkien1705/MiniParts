import React, { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { api, downloadExport, exportCurrentTable, fmtDT, fmtMoney } from '../api';
import { Drawer, Modal, PaginationBar, usePagination, rd } from '../components/UiComponents';
import { PartsPending } from '../components/partsMotion.jsx';
import { STOCK_CARD_CREDENTIAL_EVENT, stockCardFilterKey, stockCardPath, stockCardOwner, sameStockCardOwner, decodeStockCard } from './stockCardModel.mjs';
import './stockCardWorkspace.css';

const VI_STATUS = {
  Draft: ['Bản nháp', 'secondary'],
  Confirmed: ['Đã xác nhận & trừ kho', 'info'],
  Shipped: ['Đã xuất giao', 'success'],
  Cancelled: ['Đã hủy', 'danger'],
  Requested: ['Yêu cầu mới', 'warning'],
  Restocked: ['Đã nhập hoàn kho', 'success'],
  CreditIssued: ['Đã giảm trừ công nợ', 'primary'],
  Normal: ['Bình thường', 'success'],
  Warning: ['Cảnh báo công nợ', 'warning'],
  Blocked: ['Khóa tín dụng', 'danger'],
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

function viStatusLabel(code) {
  return VI_STATUS[code]?.[0] || code || '—';
}

function ViStatusBadge({ status }) {
  const [label, cls] = VI_STATUS[status] || [status || '—', 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
}

// ===== 1. ĐƠN HÀNG BÁN SỈ ĐẠI LÝ =====
export function B2BOrdersPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [dealers, setDealers] = useState([]);
  const [parts, setParts] = useState([]);
  const [statusFilter, setStatusFilter] = useState('');
  const [dealerFilter, setDealerFilter] = useState('');
  const [selected, setSelected] = useState(null);
  const [createOpen, setCreateOpen] = useState(false);
  const [xmlPreview, setXmlPreview] = useState(null);
  const [rmas, setRmas] = useState([]);
  const [tab, setTab] = useState('orders');
  const [form, setForm] = useState({ dealerCode: 'VN001', note: '', lines: [{ sku: 'PT-OIL-5W30', qty: 5 }] });

  async function load() {
    try {
      const qs = new URLSearchParams();
      if (statusFilter) qs.set('status', statusFilter);
      if (dealerFilter) qs.set('dealer', dealerFilter);
      const [ordRes, dlRes, ptRes, rmaRes] = await Promise.all([
        api('/api/orders?' + qs.toString()),
        api('/api/v1/master/dealers'),
        api('/api/parts?pageSize=200'),
        api('/api/v1/sales-returns'),
      ]);
      setItems(ordRes.items || []);
      setDealers(dlRes.items || []);
      setParts(ptRes.items || []);
      setRmas(rmaRes.items || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [statusFilter, dealerFilter]);

  useEffect(() => {
    if (tab === 'rma') {
      setSubbarActions(
        <>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'xlsx',
                'Phieu tra hang va Giam tru cong no Dai ly',
                ['Số phiếu trả', 'Đơn hàng gốc', 'Mã đại lý', 'Lý do trả hàng', 'Giá trị hoàn (đ)', 'Trạng thái'],
                rmas.map((r) => [r.rmaNo, r.orderNo, r.dealerCode, r.reason, r.totalRefund, viStatusLabel(r.status)])
              )
            }
          >
            Xuất Excel phiếu trả hàng
          </button>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'pdf',
                'DANH SACH PHIEU TRA HANG & GIAM TRU CONG NO DAI LY',
                ['Số phiếu trả', 'Đơn gốc', 'Đại lý', 'Lý do trả hàng', 'Giá trị hoàn', 'Trạng thái'],
                rmas.map((r) => [r.rmaNo, r.orderNo, r.dealerCode, r.reason, fmtMoney(r.totalRefund), viStatusLabel(r.status)])
              )
            }
          >
            In PDF phiếu trả hàng
          </button>
          <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
            + Tạo đơn bán sỉ đại lý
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
              'Don hang ban si Dai ly',
              ['Số đơn hàng', 'Đại lý', 'Trạng thái', 'Tổng tiền (đ)', 'Ngày tạo', 'Xác nhận', 'Xuất giao'],
              items.map((o) => [o.orderNo, o.dealerCode, viStatusLabel(o.status), o.total, fmtDT(o.createdAt), fmtDT(o.confirmedAt), fmtDT(o.shippedAt)])
            )
          }
        >
          Xuất Excel đơn hàng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'DANH SACH DON HANG BAN SI DAI LY',
              ['Số đơn hàng', 'Đại lý', 'Trạng thái', 'Tổng tiền', 'Ngày tạo'],
              items.map((o) => [o.orderNo, o.dealerCode, viStatusLabel(o.status), fmtMoney(o.total), fmtDT(o.createdAt)])
            )
          }
        >
          In PDF đơn hàng
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tạo đơn bán sỉ đại lý
        </button>
      </>
    );
  }, [items, rmas, tab]);

  const pag = usePagination(items, 15);
  const rmaPag = usePagination(rmas, 15);

  async function openDetail(orderNo) {
    try {
      const d = await api(`/api/orders/${encodeURIComponent(orderNo)}`);
      setSelected(d);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function openTt78Xml(orderNo) {
    try {
      const d = await api(`/api/v1/invoices/tt78/order/${encodeURIComponent(orderNo)}/xml`);
      setXmlPreview(d);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function overrideCredit(orderNo) {
    const reason = window.prompt('Nhập lý do duyệt ngoại lệ vượt hạn mức công nợ:', 'Khách hàng thân thiết cam kết thanh toán trong 48 giờ');
    if (!reason) return;
    try {
      await api(`/api/orders/${encodeURIComponent(orderNo)}/override-credit`, { method: 'POST', body: { reason, confirmImmediately: true } });
      flash(true, `Đã duyệt ngoại lệ tín dụng cho ${orderNo}. Bây giờ có thể xác nhận và trừ kho.`);
      await openDetail(orderNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function createRmaFromOrder(ord) {
    const line = (ord.lines || [])[0];
    if (!line) return;
    const reason = window.prompt(`Tạo phiếu trả hàng cho đơn ${ord.orderNo} — Lý do trả:`, 'Đại lý đặt nhầm mã hoặc dư tồn kho');
    if (!reason) return;
    try {
      const r = await api('/api/v1/sales-returns', {
        method: 'POST',
        body: { orderNo: ord.orderNo, reason, lines: [{ sku: line.sku, qty: 1, condition: 'Good' }] },
      });
      flash(true, `Đã tạo phiếu trả hàng ${r.rmaNo}.`);
      setTab('rma');
      setSelected(null);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function processRma(rmaNo, action) {
    try {
      await api(`/api/v1/sales-returns/${encodeURIComponent(rmaNo)}/${action}`, { method: 'POST' });
      flash(true, action === 'restock' ? `Đã nhập hoàn kho & giảm công nợ cho ${rmaNo}.` : `Đã phát hành phiếu giảm trừ công nợ cho ${rmaNo}.`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function act(orderNo, action, msg) {
    try {
      await api(`/api/orders/${encodeURIComponent(orderNo)}/${action}`, { method: 'POST' });
      flash(true, msg);
      setSelected(null);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function createOrder(e) {
    e.preventDefault();
    try {
      await api('/api/orders', {
        method: 'POST',
        body: { dealerCode: form.dealerCode, note: form.note || null, lines: form.lines.map((l) => ({ sku: l.sku, qty: Number(l.qty || 1) })) },
      });
      setCreateOpen(false);
      flash(true, 'Đã tạo đơn hàng bán sỉ đại lý ở trạng thái bản nháp.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="row" style={{ marginBottom: 12 }}>
        <button type="button" className={`btn sm ${tab === 'orders' ? '' : 'ghost'}`} onClick={() => setTab('orders')}>
          Đơn hàng bán sỉ đại lý ({items.length})
        </button>
        <button type="button" className={`btn sm ${tab === 'rma' ? '' : 'ghost'}`} onClick={() => setTab('rma')}>
          Phiếu trả hàng &amp; Giảm trừ công nợ ({rmas.length})
        </button>
      </div>

      {tab === 'rma' ? (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Số phiếu trả hàng</th>
                  <th>Đơn hàng gốc</th>
                  <th>Đại lý</th>
                  <th>Lý do trả hàng</th>
                  <th className="right">Giá trị hoàn</th>
                  <th>Trạng thái</th>
                  <th className="right">Xử lý</th>
                </tr>
              </thead>
              <tbody>
                {rmaPag.paged.map((r) => (
                  <tr key={r.id} {...rd(r)}>
                    <td className="mono"><b>{r.rmaNo}</b></td>
                    <td className="mono">{r.orderNo}</td>
                    <td className="mono">{r.dealerCode}</td>
                    <td>{r.reason}</td>
                    <td className="right tnum"><b>{fmtMoney(r.totalRefund)}</b></td>
                    <td><ViStatusBadge status={r.status} /></td>
                    <td className="right">
                      {r.status === 'Requested' && (
                        <button type="button" className="btn xs success" onClick={() => processRma(r.rmaNo, 'restock')}>
                          Nhập hoàn kho &amp; trừ nợ
                        </button>
                      )}
                      {r.status === 'Restocked' && (
                        <button type="button" className="btn xs info" onClick={() => processRma(r.rmaNo, 'credit')}>
                          Chốt phiếu giảm trừ công nợ
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <PaginationBar {...rmaPag} onPageChange={rmaPag.setPage} onPageSizeChange={rmaPag.setPageSize} />
        </div>
      ) : (
        <>
          <div className="filter-bar">
            <div className="f-item" style={{ maxWidth: 220 }}>
              <label>Trạng thái đơn</label>
              <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
                <option value="">Tất cả</option>
                <option value="Draft">Bản nháp</option>
                <option value="Confirmed">Đã xác nhận &amp; trừ kho</option>
                <option value="Shipped">Đã xuất giao</option>
                <option value="Cancelled">Đã hủy</option>
              </select>
            </div>
            <div className="f-item" style={{ maxWidth: 240 }}>
              <label>Đại lý bán sỉ</label>
              <select value={dealerFilter} onChange={(e) => setDealerFilter(e.target.value)}>
                <option value="">Tất cả đại lý</option>
                {dealers.map((d) => (
                  <option key={d.dealerCode} value={d.dealerCode}>
                    {d.dealerCode} — {d.name}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="card" style={{ padding: 0 }}>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Số đơn hàng</th>
                    <th>Đại lý đặt</th>
                    <th className="right">Tổng tiền</th>
                    <th>Ngày tạo</th>
                    <th>Trạng thái</th>
                    <th className="right">Chứng từ</th>
                  </tr>
                </thead>
                <tbody>
                  {pag.paged.map((o) => (
                    <tr key={o.orderNo} {...rd(o, () => openDetail(o.orderNo))}>
                      <td className="mono">
                        <b>{o.orderNo}</b>
                      </td>
                      <td className="mono">{o.dealerCode}</td>
                      <td className="right tnum">
                        <b>{fmtMoney(o.total)}</b>
                      </td>
                      <td className="mono">{fmtDT(o.createdAt)}</td>
                      <td>
                        <ViStatusBadge status={o.status} />
                      </td>
                      <td className="right" onClick={(e) => e.stopPropagation()}>
                        <div className="row" style={{ justifyContent: 'flex-end' }}>
                          <button type="button" className="btn xs ghost" onClick={() => openTt78Xml(o.orderNo)}>
                            HĐĐT XML
                          </button>
                          <button
                            type="button"
                            className="btn xs ghost"
                            onClick={() =>
                              downloadExport(`/api/v1/export/orders/${encodeURIComponent(o.orderNo)}/slip.pdf`, `phieu-dat-phu-tung-${o.orderNo}.pdf`).catch(
                                (err) => flash(false, err.message)
                              )
                            }
                          >
                            In phiếu PDF
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
          </div>
        </>
      )}

      {selected && (
        <Drawer
          title={`Đơn hàng phụ tùng ${selected.orderNo}`}
          onClose={() => setSelected(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setSelected(null)}>
                Đóng
              </button>
              <button type="button" className="btn ghost sm" onClick={() => openTt78Xml(selected.orderNo)}>
                Xem HĐĐT XML (TT78)
              </button>
              <button
                type="button"
                className="btn ghost sm"
                onClick={() =>
                  downloadExport(`/api/v1/export/orders/${encodeURIComponent(selected.orderNo)}/slip.pdf`, `phieu-${selected.orderNo}.pdf`).catch(
                    (e) => flash(false, e.message)
                  )
                }
              >
                In phiếu PDF
              </button>
              {selected.status === 'Draft' && (
                <>
                  {!selected.creditOverrideApproved && (
                    <button type="button" className="btn warning sm" onClick={() => overrideCredit(selected.orderNo)}>
                      Duyệt vượt hạn mức nợ
                    </button>
                  )}
                  <button type="button" className="btn sm" onClick={() => act(selected.orderNo, 'confirm', 'Đã xác nhận đơn, kiểm tra tín dụng và trừ tồn kho.')}>
                    Xác nhận &amp; trừ kho
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => act(selected.orderNo, 'cancel', 'Đã hủy đơn hàng.')}>
                    Hủy đơn
                  </button>
                </>
              )}
              {selected.status === 'Confirmed' && (
                <>
                  <button type="button" className="btn success sm" onClick={() => act(selected.orderNo, 'ship', 'Đã xuất giao đại lý.')}>
                    Xuất giao đại lý
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => act(selected.orderNo, 'cancel', 'Đã hủy đơn & hoàn kho.')}>
                    Hủy &amp; hoàn kho
                  </button>
                </>
              )}
              {selected.status === 'Shipped' && (
                <button type="button" className="btn warning sm" onClick={() => createRmaFromOrder(selected)}>
                  Tạo phiếu trả hàng
                </button>
              )}
            </>
          }
        >
          <div className="dl">
            <div className="dl-item">
              <span className="k">Đại lý</span>
              <span className="v mono">{selected.dealerCode}</span>
            </div>
            <div className="dl-item">
              <span className="k">Tổng giá trị</span>
              <span className="v tnum">
                <b>{fmtMoney(selected.total)}</b>
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Trạng thái</span>
              <span className="v">
                <ViStatusBadge status={selected.status} />
              </span>
            </div>
          </div>

          <div className="section-h">Chi tiết dòng hàng ({(selected.lines || []).length})</div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã phụ tùng</th>
                  <th>Tên phụ tùng</th>
                  <th className="right">Số lượng</th>
                  <th className="right">Đơn giá</th>
                  <th className="right">Thành tiền</th>
                </tr>
              </thead>
              <tbody>
                {(selected.lines || []).map((l, idx) => (
                  <tr key={idx} {...rd(l)}>
                    <td className="mono">{l.sku}</td>
                    <td>{l.name}</td>
                    <td className="right tnum">{l.qty}</td>
                    <td className="right tnum">{fmtMoney(l.unitPrice)}</td>
                    <td className="right tnum">
                      <b>{fmtMoney(l.lineTotal)}</b>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Drawer>
      )}

      {createOpen && (
        <Modal
          title="Tạo đơn đặt phụ tùng bán sỉ đại lý"
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>
                Hủy
              </button>
              <button type="submit" form="b2bForm" className="btn sm">
                Tạo đơn đại lý
              </button>
            </>
          }
        >
          <form id="b2bForm" onSubmit={createOrder}>
            <div className="form-grid" style={{ marginBottom: 12 }}>
              <div>
                <label>Đại lý bán sỉ *</label>
                <select value={form.dealerCode || ''} onChange={(e) => setForm({ ...form, dealerCode: e.target.value })}>
                  <option value="">-- Chọn đại lý --</option>
                  {dealers.map((d) => (
                    <option key={d.dealerCode} value={d.dealerCode}>
                      {d.dealerCode} — {d.name} ({viStatusLabel(d.creditStatus)})
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Ghi chú đơn hàng</label>
                <input value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} placeholder="Giao chành xe / bến xe..." />
              </div>
            </div>
            <div className="section-h">Danh sách phụ tùng đặt mua</div>
            {form.lines.map((ln, idx) => (
              <div className="row" key={idx} style={{ marginBottom: 8 }}>
                <select
                  style={{ flex: 2 }}
                  value={ln.sku || ''}
                  onChange={(e) => {
                    const next = [...form.lines];
                    next[idx] = { ...ln, sku: e.target.value };
                    setForm({ ...form, lines: next });
                  }}
                >
                  <option value="">-- Chọn phụ tùng --</option>
                  {parts.map((p) => (
                    <option key={p.sku} value={p.sku}>
                      {p.sku} — {p.name} ({fmtMoney(p.price)} · Khả dụng: {p.availableQty})
                    </option>
                  ))}
                </select>
                <input
                  type="number"
                  min="1"
                  style={{ width: 90 }}
                  value={ln.qty}
                  onChange={(e) => {
                    const next = [...form.lines];
                    next[idx] = { ...ln, qty: e.target.value };
                    setForm({ ...form, lines: next });
                  }}
                />
                {form.lines.length > 1 && (
                  <button
                    type="button"
                    className="btn xs danger"
                    onClick={() => setForm({ ...form, lines: form.lines.filter((_, i) => i !== idx) })}
                  >
                    Xóa
                  </button>
                )}
              </div>
            ))}
            <button
              type="button"
              className="btn xs ghost"
              onClick={() => setForm({ ...form, lines: [...form.lines, { sku: parts[0]?.sku || 'PT-FILTER-OIL', qty: 2 }] })}
            >
              + Thêm dòng phụ tùng
            </button>
          </form>
        </Modal>
      )}

      {xmlPreview && (
        <Modal title={`Hóa đơn điện tử Thông tư 78 (2.1.0) — ${xmlPreview.docNo}`} onClose={() => setXmlPreview(null)}>
          <div className="row" style={{ marginBottom: 10 }}>
            <span className="badge primary">Mẫu số: {xmlPreview.mauSo}</span>
            <span className="badge success">{xmlPreview.passedAll ? 'Đạt chuẩn Thông tư 78' : 'Cảnh báo'}</span>
            <span className="tnum">Tổng thanh toán: <b>{fmtMoney(xmlPreview.grandTotal)}</b></span>
          </div>
          <div style={{ marginBottom: 10, fontSize: 12 }}>
            {(xmlPreview.checks || []).map((c, idx) => (
              <div key={idx}>{c.ok ? '✓' : '✗'} {c.name}</div>
            ))}
          </div>
          <pre style={{ maxHeight: 320, overflow: 'auto', padding: 10, background: '#0f172a', color: '#e2e8f0', borderRadius: 8, fontSize: 11.5 }}>{xmlPreview.xml}</pre>
        </Modal>
      )}
    </>
  );
}

// ===== 2. THẺ KHO & NHẬT KÝ NHẬP XUẤT TỒN =====
export function MovementsPage({ setSubbarActions, onOpenPart, movementActor }) {
  const [sku, setSku] = useState('');
  const [typeFilter, setTypeFilter] = useState('');
  const [whFilter, setWhFilter] = useState('');
  const filters = {sku,type:typeFilter,warehouse:whFilter};
  const filterKey = stockCardFilterKey(filters);
  const latest = useRef({}); latest.current = {movementActor,filters,filterKey};
  const alive = useRef(true), active = useRef(null), receipt = useRef(null);
  const revoked = useRef(false), leftDocument = useRef(false);
  const previousActor = useRef(movementActor);
  const [state,setState] = useState({phase:'idle'});
  const ownerNow = () => stockCardOwner(latest.current.movementActor, revoked.current || leftDocument.current);
  const currentReceipt = () => {
    const value=receipt.current;
    return value && sameStockCardOwner(value.owner,ownerNow()) && value.filterKey===latest.current.filterKey ? value : null;
  };
  const visible = state.phase==='ready' && state.receipt===currentReceipt() ? state.receipt : null;
  const visibleItems = visible?.data.items ?? [];
  const phase = visible ? 'ready' : !ownerNow() ? 'held' : state.phase==='ready' ? 'idle' : state.phase;
  const pag = usePagination(visibleItems,15);
  const invalidate = (next='idle') => {
    active.current?.abort.abort(); active.current=null; receipt.current=null;
    if(alive.current) setState({phase:next});
  };
  const edit = (setter,value) => { invalidate(ownerNow()?'idle':'held'); pag.setPage(1); setter(value); };
  async function load() {
    const owner=ownerNow(),draft=latest.current, path=stockCardPath(draft.filters);
    invalidate(owner&&path?'loading':'held'); pag.setPage(1);
    if(!owner||!path) return;
    const ticket={owner,filterKey:draft.filterKey,filters:{...draft.filters},abort:new AbortController()};
    active.current=ticket;
    const current=()=>alive.current && active.current===ticket && !ticket.abort.signal.aborted &&
      sameStockCardOwner(ticket.owner,ownerNow()) && latest.current.filterKey===ticket.filterKey;
    try {
      const raw=await api(path,{stockCardRead:true,stockCardCredential:owner.credential,signal:ticket.abort.signal});
      if(!current()) return;
      const data=decodeStockCard(raw,ticket.filters);
      active.current=null;
      if(!data){setState({phase:'held'});return;}
      const accepted={owner:ticket.owner,filterKey:ticket.filterKey,data};
      receipt.current=accepted; setState({phase:'ready',receipt:accepted});
    } catch(e) {
      if(!current()) return;
      active.current=null;
      setState({phase:e?.message==='AUTH_REQUIRED'?'held':'error'});
    }
  }
  useLayoutEffect(()=>{
    if(previousActor.current!==movementActor){
      previousActor.current=movementActor;
      invalidate('held');
    }
  },[movementActor]);
  useEffect(()=>{
    alive.current=true;
    const auth=()=>{revoked.current=true;invalidate('held');};
    const pagehide=()=>{leftDocument.current=true;invalidate('held');};
    const hold=()=>invalidate('held');
    const hidden=()=>{if(document.hidden)hold();};
    const storage=event=>{if(event.key===null||event.key==='miniparts_apikey')hold();};
    const check=()=>{
      const ticket=active.current||receipt.current;
      if(ticket&&!sameStockCardOwner(ticket.owner,ownerNow()))hold();
    };
    window.addEventListener('vina:auth-changed',auth);
    window.addEventListener(STOCK_CARD_CREDENTIAL_EVENT,hold);
    window.addEventListener('storage',storage);
    window.addEventListener('pagehide',pagehide);
    window.addEventListener('popstate',hold);
    window.addEventListener('hashchange',hold);
    document.addEventListener('visibilitychange',hidden);
    // Local owner comparison only, never a background read. Native save event handles its own key change immediately.
    const watch=window.setInterval(check,500);
    let mounted=true;
    queueMicrotask(()=>{if(mounted)load();});
    return ()=>{
      mounted=false;alive.current=false;active.current?.abort.abort();active.current=null;receipt.current=null;
      window.clearInterval(watch);
      window.removeEventListener('vina:auth-changed',auth);
      window.removeEventListener(STOCK_CARD_CREDENTIAL_EVENT,hold);
      window.removeEventListener('storage',storage);
      window.removeEventListener('pagehide',pagehide);
      window.removeEventListener('popstate',hold);
      window.removeEventListener('hashchange',hold);
      document.removeEventListener('visibilitychange',hidden);
    };
  },[]);
  useLayoutEffect(()=>{
    if(!visible||!visible.data.items.length){setSubbarActions(null);return;}
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() => { const accepted=currentReceipt(); if(accepted!==visible) return; const items=accepted.data.items; return exportCurrentTable(
              'xlsx',
              'The kho Nhap Xuat Ton',
              ['Thời gian', 'Mã phụ tùng', 'Tên phụ tùng', 'Loại giao dịch', 'Số lượng', 'Tồn sau', 'Chứng từ', 'Kho', 'Diễn giải'],
              items.map((m) => [fmtDT(m.at), m.sku, m.partName, viStatusLabel(m.movementType), m.qty, m.balanceAfter, m.refNo || '', m.warehouseCode, m.note || ''])
            ); }
          }
        >
          Xuất Excel thẻ kho
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() => { const accepted=currentReceipt(); if(accepted!==visible) return; const items=accepted.data.items; return exportCurrentTable(
              'pdf',
              'SO THE KHO & NHAT KY NHAP XUAT TON',
              ['Thời gian', 'Mã phụ tùng', 'Loại giao dịch', 'Số lượng', 'Tồn sau', 'Chứng từ', 'Kho'],
              items.slice(0, 120).map((m) => [fmtDT(m.at), m.sku, viStatusLabel(m.movementType), m.qty > 0 ? `+${m.qty}` : `${m.qty}`, m.balanceAfter, m.refNo || '—', m.warehouseCode])
            ); }
          }
        >
          In PDF thẻ kho
        </button>
      </>
    );
    return ()=>setSubbarActions(null);
  },[visible,setSubbarActions]);

  const openPart = (m) => {
    const accepted=currentReceipt();
    if(accepted && accepted.data.items.includes(m)) onOpenPart(m.sku);
  };
  const phaseText={
    idle:'Bộ lọc đã thay đổi. Bấm Lọc thẻ kho để đọc lại.',
    held:'Chưa xác minh được dữ liệu theo phiên hoặc bộ lọc hiện tại. Bấm Lọc thẻ kho sau khi kiểm tra phiên.',
    error:'Chưa tải được thẻ kho. Không dùng dữ liệu lần đọc trước.',
  };
  return (
    <section className="mp-stockcard-workspace" data-stockcard-phase={phase} aria-labelledby="mp-stockcard-heading">
      <header className="mp-stockcard-intro">
        <div>
          <span className="mp-stockcard-kicker">Nhật ký nhập · xuất · tồn</span>
          <h2 id="mp-stockcard-heading">Thẻ kho</h2>
          <p>Tra cứu phát sinh đã ghi sổ theo mã phụ tùng, loại giao dịch và kho.</p>
        </div>
        <span className="mp-stockcard-read-label">Chỉ đọc lịch sử</span>
      </header>
      <form className="mp-stockcard-filters" onSubmit={e=>{e.preventDefault();load();}}>
        <div className="f-item">
          <label htmlFor="mp-stockcard-sku">Mã phụ tùng (khớp một phần)</label>
          <input id="mp-stockcard-sku" value={sku} onChange={e=>edit(setSku,e.target.value)} placeholder="VD: PT-OIL-5W30..." />
        </div>
        <div className="f-item">
          <label htmlFor="mp-stockcard-type">Loại giao dịch</label>
          <select id="mp-stockcard-type" value={typeFilter} onChange={e=>edit(setTypeFilter,e.target.value)}>
            <option value="">Tất cả loại giao dịch</option>
            <option value="IN">Nhập kho (+)</option>
            <option value="OUT">Xuất kho (-)</option>
            <option value="PO_IN">Nhập từ đơn mua hàng (+)</option>
            <option value="WORKSHOP_OUT">Xuất xưởng sửa chữa (-)</option>
            <option value="WORKSHOP_RETURN">Hoàn trả từ xưởng (+)</option>
            <option value="TRANSFER_OUT">Xuất điều chuyển (-)</option>
            <option value="TRANSFER_IN">Nhận điều chuyển (+)</option>
            <option value="CYCLE_ADJUST">Điều chỉnh kiểm kê</option>
            <option value="ORDER_OUT">Xuất đơn bán sỉ đại lý</option>
            <option value="RMA_IN">Nhập hàng đại lý trả lại (+)</option>
            <option value="ORDER_CANCEL">Hoàn kho hủy đơn</option>
          </select>
        </div>
        <div className="f-item">
          <label htmlFor="mp-stockcard-warehouse">Kho (đúng mã)</label>
          <input id="mp-stockcard-warehouse" value={whFilter} onChange={e=>edit(setWhFilter,e.target.value)} placeholder="KHO-PT01" />
        </div>
        <button type="submit" className="btn sm mp-stockcard-filter-button" disabled={!ownerNow()}>Lọc thẻ kho</button>
      </form>
      <div className="mp-stockcard-state" data-pending={phase==='loading'} aria-busy={phase==='loading'}>
        {phase==='loading' ? <PartsPending compact label="Đang đọc thẻ kho…" /> : visible ? (
          <div role="status">
            <strong>{visible.data.count.toLocaleString('vi-VN')} / {visible.data.totalCount.toLocaleString('vi-VN')} phát sinh phù hợp</strong>
            <span>{visible.data.limited?'Đã đọc tối đa 500 phát sinh mới nhất; không phải toàn bộ lịch sử.':'Đã đọc các phát sinh phù hợp trong lần đọc này.'}</span>
          </div>
        ) : <div role={phase==='error'?'alert':'status'}><strong>{phaseText[phase]||phaseText.held}</strong><span>Không hiện hoặc xuất lại kết quả cũ.</span></div>}
      </div>
      <p className="mp-stockcard-explain">Tồn sau là số tồn tổng của SKU được ghi nhận tại lần phát sinh, không phải tồn riêng của kho trên dòng hoặc số hiện tại. Không cộng các dòng khác mã, khác kho hay khác thời điểm.</p>
      {visible && visibleItems.length>0 && <p className="mp-stockcard-explain" data-stockcard-export-scope>Excel: toàn bộ {visible.data.count} dòng của lần đọc này (tối đa 500). PDF: {Math.min(120,visible.data.count)} dòng mới nhất của lần đọc này (tối đa 120).</p>}
      {visible && visibleItems.length===0 && <div className="mp-stockcard-empty" role="status">Không có phát sinh phù hợp với bộ lọc đã đọc.</div>}
      {visible && visibleItems.length>0 && (
        <div className="mp-stockcard-ledger">
          <div className="mp-stockcard-table-wrap">
            <table className="mp-stockcard-table" role="table">
              <thead><tr role="row">
                <th scope="col">Thời gian</th><th scope="col">Mã phụ tùng</th><th scope="col">Tên phụ tùng</th>
                <th scope="col">Loại giao dịch</th><th scope="col" className="right">Số lượng</th>
                <th scope="col" className="right">Tồn sau ghi sổ (SKU)</th><th scope="col">Chứng từ</th>
                <th scope="col">Kho</th><th scope="col">Diễn giải</th>
              </tr></thead>
              <tbody>
                {pag.paged.map(m=>(
                  <tr key={m.id} role="row" {...rd(m,()=>openPart(m))}>
                    <td className="mono" role="cell"><span aria-hidden="true" className="mp-stockcard-mobile-label">Thời gian</span>{fmtDT(m.at)}</td>
                    <td className="mono" role="cell"><span aria-hidden="true" className="mp-stockcard-mobile-label">Mã phụ tùng</span><button type="button" className="mp-stockcard-part-link" aria-label={'Xem phụ tùng '+m.sku} onDoubleClick={e=>e.stopPropagation()} onClick={()=>openPart(m)}>{m.sku}</button></td>
                    <td role="cell"><span aria-hidden="true" className="mp-stockcard-mobile-label">Tên phụ tùng</span>{m.partName}</td>
                    <td role="cell"><span aria-hidden="true" className="mp-stockcard-mobile-label">Loại giao dịch</span><ViStatusBadge status={m.movementType}/></td>
                    <td className="right tnum" role="cell"><span aria-hidden="true" className="mp-stockcard-mobile-label">Số lượng</span><b className="mp-stockcard-qty" data-direction={m.qty>0?'in':m.qty<0?'out':'zero'}>{m.qty>0?'+'+m.qty:m.qty}</b></td>
                    <td className="right tnum" role="cell"><span aria-hidden="true" className="mp-stockcard-mobile-label">Tồn sau ghi sổ (SKU)</span>{m.balanceAfter}</td>
                    <td className="mono" role="cell"><span aria-hidden="true" className="mp-stockcard-mobile-label">Chứng từ</span>{m.refNo||'—'}</td>
                    <td className="mono" role="cell"><span aria-hidden="true" className="mp-stockcard-mobile-label">Kho</span>{m.warehouseCode}</td>
                    <td className="mp-stockcard-note" role="cell"><span aria-hidden="true" className="mp-stockcard-mobile-label">Diễn giải</span>{m.note||'—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
        </div>
      )}
    </section>
  );
}
