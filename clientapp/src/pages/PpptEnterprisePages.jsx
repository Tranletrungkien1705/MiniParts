import React, { useCallback, useEffect, useState } from 'react';
import { api, downloadTableExport, fmtDate, fmtMoney } from '../api';
import { StatusBadge } from '../components/UiComponents';

function Badge({ text }) {
  return <StatusBadge status={text} />;
}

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

function DataTable({ columns, rows, empty }) {
  if (!rows || rows.length === 0) return empty || <EmptyState text="Chưa có dữ liệu." />;
  return (
    <div className="table-wrap" style={{ overflowX: 'auto' }}>
      <table>
        <thead>
          <tr>
            {columns.map((c) => <th key={c.key}>{c.label}</th>)}
          </tr>
        </thead>
        <tbody>
          {rows.map((r, idx) => (
            <tr key={r.id || r.requestNo || r.orderNo || r.noteNo || r.docNo || r.quoteNo || r.invoiceNo || r.journalNo || r.tid || idx}>
              {columns.map((c) => <td key={c.key}>{c.render ? c.render(r) : (r[c.key] ?? '—')}</td>)}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function openVoucherPdf(url, flash) {
  window.open(url, '_blank', 'noopener,noreferrer');
  flash?.(true, 'Đang mở phiếu PDF chuẩn Unicode tiếng Việt...');
}

// =========================================================================
// 1. GIÁ SẢN PHẨM PPPT: ReqChangePrdPrice + ReqPrdPrice (2 cấp) + Job 4 khối
// =========================================================================
export function PpptPricingWorkflowPage({ setSubbarActions, flash }) {
  const [tab, setTab] = useState('change');
  const [changeReqs, setChangeReqs] = useState([]);
  const [quoteReqs, setQuoteReqs] = useState([]);
  const [jobRuns, setJobRuns] = useState([]);
  const [busy, setBusy] = useState(false);

  const [changeForm, setChangeForm] = useState({ priceListCode: 'BG-DL-TIER1', channelCode: 'DEALER_B2B', reason: 'Cập nhật giá OEM quý mới', sku: 'PT-OIL-5W30', newPrice: 360000, vatRate: 8 });
  const [quoteForm, setQuoteForm] = useState({ dealerCode: 'VN001', channelCode: 'DEALER_B2B', purpose: 'Báo giá lô bảo dưỡng đại lý', sku: 'PT-BRAKE-PAD', qty: 10, proposedPrice: 820000 });

  const load = useCallback(async () => {
    try {
      const [c, q, j] = await Promise.all([
        api.get('/api/v1/pppt/price-change-requests'),
        api.get('/api/v1/pppt/price-quote-requests'),
        api.get('/api/v1/pppt/jobs/price-sync'),
      ]);
      setChangeReqs(c.items || []);
      setQuoteReqs(q.items || []);
      setJobRuns(j.items || []);
    } catch (e) { flash?.(false, e.message); }
  }, [flash]);

  useEffect(() => { load(); }, [load]);

  useEffect(() => {
    setSubbarActions?.(
      <>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'change'
            ? changeReqs.map(r => [r.requestNo, r.priceListCode, r.channelCode, r.status, r.createdBy, r.approvedBy || '-', fmtDate(r.createdAt)])
            : tab === 'quote'
              ? quoteReqs.map(r => [r.requestNo, r.dealerCode, r.status, r.createdBy, r.level1ApprovedBy || '-', r.level2ApprovedBy || '-', fmtDate(r.createdAt)])
              : jobRuns.map(j => [j.tid, j.triggeredBy, j.overallStatus, `${j.block1InactiveStatus} (${j.block1Count})`, `${j.block2ActiveStatus} (${j.block2Count})`, `${j.block3SendDmsStatus} (${j.block3Count})`, j.block4SendMailStatus]);
          const cols = tab === 'change'
            ? ['Mã ĐN', 'Bảng giá', 'Kênh', 'Trạng thái', 'Người lập', 'Người duyệt', 'Ngày tạo']
            : tab === 'quote'
              ? ['Mã YC', 'Đại lý', 'Trạng thái', 'Người lập', 'Duyệt Cấp 1', 'Duyệt Cấp 2', 'Ngày tạo']
              : ['TID', 'Kích hoạt bởi', 'Kết quả', 'Khối 1 Inactive', 'Khối 2 Active', 'Khối 3 DMS', 'Khối 4 Mail'];
          return downloadTableExport('xlsx', `PPPT Giá - ${tab}`, cols, rows, `pppt-gia-${tab}.xlsx`);
        }}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'change'
            ? changeReqs.map(r => [r.requestNo, r.priceListCode, r.status, r.createdBy, r.approvedBy || '-'])
            : tab === 'quote'
              ? quoteReqs.map(r => [r.requestNo, r.dealerCode, r.status, r.level1ApprovedBy || '-', r.level2ApprovedBy || '-'])
              : jobRuns.map(j => [j.tid, j.overallStatus, j.block1InactiveStatus, j.block2ActiveStatus, j.block3SendDmsStatus, j.block4SendMailStatus]);
          const cols = tab === 'change' ? ['Mã ĐN', 'Bảng giá', 'Trạng thái', 'Người lập', 'Người duyệt']
            : tab === 'quote' ? ['Mã YC', 'Đại lý', 'Trạng thái', 'Duyệt Cấp 1', 'Duyệt Cấp 2']
              : ['TID', 'Kết quả', 'Khối 1', 'Khối 2', 'Khối 3', 'Khối 4'];
          return downloadTableExport('pdf', `PPPT Giá - ${tab}`, cols, rows, `pppt-gia-${tab}.pdf`);
        }}>In / Tải PDF</button>
      </>
    );
  }, [tab, changeReqs, quoteReqs, jobRuns, setSubbarActions]);

  async function createChangeReq(e) {
    e.preventDefault(); setBusy(true);
    try {
      await api.post('/api/v1/pppt/price-change-requests', {
        priceListCode: changeForm.priceListCode, channelCode: changeForm.channelCode, reason: changeForm.reason,
        lines: [{ partSku: changeForm.sku, newPriceBeforeVat: Number(changeForm.newPrice), vatRate: Number(changeForm.vatRate) }]
      });
      flash?.(true, 'Đã lập Đề nghị đổi giá (ReqChangePrdPrice).');
      await load();
    } catch (err) { flash?.(false, err.message); } finally { setBusy(false); }
  }

  async function createQuoteReq(e) {
    e.preventDefault(); setBusy(true);
    try {
      await api.post('/api/v1/pppt/price-quote-requests', {
        dealerCode: quoteForm.dealerCode, channelCode: quoteForm.channelCode, purpose: quoteForm.purpose,
        lines: [{ partSku: quoteForm.sku, qty: Number(quoteForm.qty), proposedPrice: Number(quoteForm.proposedPrice) }]
      });
      flash?.(true, 'Đã lập Đề nghị cung cấp giá 2 cấp (ReqPrdPrice).');
      await load();
    } catch (err) { flash?.(false, err.message); } finally { setBusy(false); }
  }

  async function runPriceSyncJob() {
    setBusy(true);
    try {
      const r = await api.post('/api/v1/pppt/jobs/price-sync/run', { triggeredBy: 'Thủ công trên UI' });
      flash?.(true, `Job 4 khối DMSJob_SyncForInvPrdPrice hoàn tất: ${r.overallStatus} (TID ${r.tid}).`);
      await load();
    } catch (err) { flash?.(false, err.message); } finally { setBusy(false); }
  }

  return (
    <div>
      <PageHeader title="Quản trị Giá PPPT & Job Đồng bộ DMS40" subtitle="ReqChangePrdPrice · ReqPrdPrice (Duyệt 2 cấp Maker ≠ Checker) · DMSJob_SyncForInvPrdPrice (4 khối)" />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'change', label: `Đề nghị Đổi giá (${changeReqs.length})` },
        { value: 'quote', label: `Đề nghị Cung cấp giá 2 cấp (${quoteReqs.length})` },
        { value: 'job', label: `Job 4 khối Đồng bộ giá (${jobRuns.length})` },
      ]} />

      {tab === 'change' && (
        <div className="card">
          <h3>Lập Đề nghị Đổi giá bán (ReqChangePrdPrice)</h3>
          <form onSubmit={createChangeReq} className="form-grid" style={{ marginBottom: 14 }}>
            <input placeholder="Bảng giá" value={changeForm.priceListCode} onChange={e => setChangeForm(f => ({ ...f, priceListCode: e.target.value }))} />
            <input placeholder="Mã SKU" value={changeForm.sku} onChange={e => setChangeForm(f => ({ ...f, sku: e.target.value }))} />
            <input type="number" placeholder="Giá trước VAT" value={changeForm.newPrice} onChange={e => setChangeForm(f => ({ ...f, newPrice: e.target.value }))} />
            <input placeholder="Lý do đổi giá" value={changeForm.reason} onChange={e => setChangeForm(f => ({ ...f, reason: e.target.value }))} />
            <button type="submit" className="btn" disabled={busy}>+ Lập Đề nghị</button>
          </form>
          <DataTable
            columns={[
              { key: 'requestNo', label: 'Số ĐN' },
              { key: 'priceListCode', label: 'Bảng giá' },
              { key: 'reason', label: 'Lý do' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'createdBy', label: 'Người lập' },
              { key: 'approvedBy', label: 'Người duyệt', render: r => r.approvedBy || '—' },
              { key: 'act', label: 'Thao tác', render: r => (
                <div className="row" style={{ gap: 6 }}>
                  {r.status === 'Draft' && <button className="btn xs ghost" onClick={async () => { try { await api.post(`/api/v1/pppt/price-change-requests/${r.requestNo}/submit`, {}); flash?.(true, 'Đã gửi duyệt'); load(); } catch (e) { flash?.(false, e.message); } }}>Gửi duyệt</button>}
                  {(r.status === 'Draft' || r.status === 'Submitted') && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/price-change-requests/${r.requestNo}/approve`, { approve: true }); flash?.(true, 'Đã duyệt & cập nhật giá'); load(); } catch (e) { flash?.(false, e.message); } }}>Duyệt & Áp giá</button>}
                </div>
              ) }
            ]}
            rows={changeReqs}
            empty={<EmptyState text="Chưa có đề nghị đổi giá nào." />}
          />
        </div>
      )}

      {tab === 'quote' && (
        <div className="card">
          <h3>Lập Đề nghị Cung cấp giá — Duyệt 2 Cấp (ReqPrdPrice)</h3>
          <form onSubmit={createQuoteReq} className="form-grid" style={{ marginBottom: 14 }}>
            <input placeholder="Mã Đại lý" value={quoteForm.dealerCode} onChange={e => setQuoteForm(f => ({ ...f, dealerCode: e.target.value }))} />
            <input placeholder="Mã SKU" value={quoteForm.sku} onChange={e => setQuoteForm(f => ({ ...f, sku: e.target.value }))} />
            <input type="number" placeholder="SL" value={quoteForm.qty} onChange={e => setQuoteForm(f => ({ ...f, qty: e.target.value }))} />
            <input type="number" placeholder="Giá đề xuất" value={quoteForm.proposedPrice} onChange={e => setQuoteForm(f => ({ ...f, proposedPrice: e.target.value }))} />
            <input placeholder="Mục đích" value={quoteForm.purpose} onChange={e => setQuoteForm(f => ({ ...f, purpose: e.target.value }))} />
            <button type="submit" className="btn" disabled={busy}>+ Lập YC Giá</button>
          </form>
          <DataTable
            columns={[
              { key: 'requestNo', label: 'Số YC' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'purpose', label: 'Mục đích' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'level1ApprovedBy', label: 'Duyệt Cấp 1', render: r => r.level1ApprovedBy || '—' },
              { key: 'level2ApprovedBy', label: 'Duyệt Cấp 2', render: r => r.level2ApprovedBy || '—' },
              { key: 'act', label: 'Thao tác', render: r => (
                <div className="row" style={{ gap: 6 }}>
                  {(r.status === 'Draft' || r.status === 'Submitted') && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/price-quote-requests/${r.requestNo}/approve-l1`, { approve: true }); flash?.(true, 'Đã duyệt Cấp 1'); load(); } catch (e) { flash?.(false, e.message); } }}>Duyệt Cấp 1</button>}
                  {r.status === 'Level1Approved' && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/price-quote-requests/${r.requestNo}/approve-l2`, { approve: true }); flash?.(true, 'Đã duyệt Cấp 2 & Ban hành'); load(); } catch (e) { flash?.(false, e.message); } }}>Duyệt Cấp 2</button>}
                </div>
              ) }
            ]}
            rows={quoteReqs}
            empty={<EmptyState text="Chưa có đề nghị cung cấp giá nào." />}
          />
        </div>
      )}

      {tab === 'job' && (
        <div className="card">
          <div className="row" style={{ justifyContent: 'space-between', marginBottom: 12 }}>
            <div>
              <h3 style={{ margin: 0 }}>DMSJob_SyncForInvPrdPrice (4 khối độc lập · Retry 3 lần · Gửi Mail)</h3>
              <p className="muted" style={{ margin: '4px 0 0' }}>Khối 1: SaveForInactive → Khối 2: SaveForActive → Khối 3: SendPartInfo_DMS → Khối 4: SendMailGuaService</p>
            </div>
            <button type="button" className="btn" disabled={busy} onClick={runPriceSyncJob}>▶ Chạy Job 4 khối ngay</button>
          </div>
          <DataTable
            columns={[
              { key: 'tid', label: 'TID (UTC)' },
              { key: 'triggeredBy', label: 'Kích hoạt' },
              { key: 'overallStatus', label: 'Trạng thái', render: r => <Badge text={r.overallStatus} /> },
              { key: 'b1', label: 'Khối 1 Inactive', render: r => `${r.block1InactiveStatus} (${r.block1Count})` },
              { key: 'b2', label: 'Khối 2 Active', render: r => `${r.block2ActiveStatus} (${r.block2Count})` },
              { key: 'b3', label: 'Khối 3 DMS', render: r => `${r.block3SendDmsStatus} (${r.block3Count})` },
              { key: 'b4', label: 'Khối 4 Mail', render: r => r.block4SendMailStatus },
              { key: 'totalAttempts', label: 'Lượt thử' },
            ]}
            rows={jobRuns}
          />
        </div>
      )}
    </div>
  );
}

// =========================================================================
// 2. KHO & VẬN CHUYỂN PPPT: InvStockOutOrder + ShpShippingNote + OS&D Claims
// =========================================================================
export function PpptWarehouseShippingPage({ setSubbarActions, flash }) {
  const [tab, setTab] = useState('stockout');
  const [stockOuts, setStockOuts] = useState([]);
  const [shipNotes, setShipNotes] = useState([]);
  const [osds, setOsds] = useState([]);
  const [soForm, setSoForm] = useState({ orderTypeCode: 'XK-BAN', warehouseCode: 'KHO-PT01', receiverName: 'Đại lý Hyundai Giải Phóng', sku: 'PT-OIL-5W30', qty: 2 });
  const [shForm, setShForm] = useState({ refType: 'B2B_ORDER', refDocNo: 'SO-2026-001', warehouseCode: 'KHO-PT01', shipMethodCode: 'GHN', destinationAddress: '123 Giải Phóng, Hà Nội', freightFee: 85000 });

  const load = useCallback(async () => {
    try {
      const [s, n, o] = await Promise.all([
        api.get('/api/v1/pppt/stock-out-orders'),
        api.get('/api/v1/pppt/shipping-notes'),
        api.get('/api/v1/pppt/osd-claims'),
      ]);
      setStockOuts(s.items || []); setShipNotes(n.items || []); setOsds(o.items || []);
    } catch (e) { flash?.(false, e.message); }
  }, [flash]);

  useEffect(() => { load(); }, [load]);

  useEffect(() => {
    setSubbarActions?.(
      <>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'stockout'
            ? stockOuts.map(r => [r.orderNo, r.orderTypeCode, r.warehouseCode, r.receiverName, r.status, r.totalCost])
            : tab === 'shipping'
              ? shipNotes.map(r => [r.noteNo, r.refDocNo, r.carrierName, r.trackingNo, r.status, r.podSignedBy || '-'])
              : osds.map(r => [r.claimNo, r.sourceType, r.refDocNo, r.partSku, r.claimType, r.claimQty, r.claimValue, r.status]);
          const cols = tab === 'stockout' ? ['Số phiếu', 'Loại XK', 'Kho', 'Người nhận', 'Trạng thái', 'Giá vốn']
            : tab === 'shipping' ? ['Số PVC', 'Chứng từ', 'Đơn vị VC', 'Mã vận đơn', 'Trạng thái', 'POD']
              : ['Mã OS&D', 'Nguồn', 'Chứng từ', 'SKU', 'Loại', 'SL', 'Giá trị', 'Trạng thái'];
          return downloadTableExport('xlsx', `PPPT Kho-Vận chuyển (${tab})`, cols, rows, `pppt-${tab}.xlsx`);
        }}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'stockout'
            ? stockOuts.map(r => [r.orderNo, r.orderTypeCode, r.warehouseCode, r.status, fmtMoney(r.totalCost)])
            : tab === 'shipping'
              ? shipNotes.map(r => [r.noteNo, r.refDocNo, r.trackingNo, r.status, r.podSignedBy || '-'])
              : osds.map(r => [r.claimNo, r.refDocNo, r.partSku, r.claimType, r.claimQty, r.status]);
          const cols = tab === 'stockout' ? ['Số phiếu', 'Loại', 'Kho', 'Trạng thái', 'Giá vốn']
            : tab === 'shipping' ? ['Số PVC', 'Chứng từ', 'Vận đơn', 'Trạng thái', 'POD']
              : ['Mã OS&D', 'Chứng từ', 'SKU', 'Loại', 'SL', 'Trạng thái'];
          return downloadTableExport('pdf', `PPPT Kho-Vận chuyển (${tab})`, cols, rows, `pppt-${tab}.pdf`);
        }}>In / Tải PDF</button>
      </>
    );
  }, [tab, stockOuts, shipNotes, osds, setSubbarActions]);

  return (
    <div>
      <PageHeader title="Yêu cầu Xuất kho · Phiếu Vận chuyển · OS&D" subtitle="InvStockOutOrder · ShpShippingNote (POD) · Khiếu nại Thừa/Thiếu/Hỏng (OS&D)" />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'stockout', label: `Yêu cầu Xuất kho (${stockOuts.length})` },
        { value: 'shipping', label: `Phiếu Vận chuyển (${shipNotes.length})` },
        { value: 'osd', label: `Khiếu nại OS&D (${osds.length})` },
      ]} />

      {tab === 'stockout' && (
        <div className="card">
          <h3>Tạo Yêu cầu Xuất kho (InvStockOutOrder)</h3>
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try {
              await api.post('/api/v1/pppt/stock-out-orders', {
                orderTypeCode: soForm.orderTypeCode, warehouseCode: soForm.warehouseCode, receiverName: soForm.receiverName,
                lines: [{ partSku: soForm.sku, requestedQty: Number(soForm.qty) }]
              });
              flash?.(true, 'Đã tạo Yêu cầu xuất kho.'); load();
            } catch (err) { flash?.(false, err.message); }
          }}>
            <select value={soForm.orderTypeCode} onChange={e => setSoForm(f => ({ ...f, orderTypeCode: e.target.value }))}>
              <option value="XK-BAN">XK-BAN · Xuất bán B2B</option>
              <option value="XK-XUONG">XK-XUONG · Xuất Xưởng RO</option>
              <option value="XK-BH">XK-BH · Xuất Bảo hành</option>
              <option value="XK-NOIBO">XK-NOIBO · Xuất Nội bộ</option>
              <option value="XK-HUY">XK-HUY · Xuất Hủy/Thanh lý</option>
            </select>
            <input placeholder="Kho" value={soForm.warehouseCode} onChange={e => setSoForm(f => ({ ...f, warehouseCode: e.target.value }))} />
            <input placeholder="Người nhận" value={soForm.receiverName} onChange={e => setSoForm(f => ({ ...f, receiverName: e.target.value }))} />
            <input placeholder="Mã SKU" value={soForm.sku} onChange={e => setSoForm(f => ({ ...f, sku: e.target.value }))} />
            <input type="number" placeholder="SL" value={soForm.qty} onChange={e => setSoForm(f => ({ ...f, qty: e.target.value }))} />
            <button type="submit" className="btn">+ Lập Phiếu XK</button>
          </form>
          <DataTable
            columns={[
              { key: 'orderNo', label: 'Số phiếu' },
              { key: 'orderTypeCode', label: 'Loại XK' },
              { key: 'warehouseCode', label: 'Kho' },
              { key: 'receiverName', label: 'Người nhận' },
              { key: 'totalCost', label: 'Giá vốn', render: r => fmtMoney(r.totalCost) },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'act', label: 'Thao tác', render: r => (
                <div className="row" style={{ gap: 6 }}>
                  {r.status === 'Draft' && <button className="btn xs ghost" onClick={async () => { try { await api.post(`/api/v1/pppt/stock-out-orders/${r.orderNo}/approve`, {}); flash?.(true, 'Đã duyệt'); load(); } catch (e) { flash?.(false, e.message); } }}>Duyệt</button>}
                  {r.status === 'Approved' && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/stock-out-orders/${r.orderNo}/issue`, {}); flash?.(true, 'Đã xuất kho & ghi GL'); load(); } catch (e) { flash?.(false, e.message); } }}>Xuất kho</button>}
                  <button className="btn xs ghost" onClick={() => openVoucherPdf(`/api/v1/export/stock-out-orders/${r.orderNo}/slip.pdf`, flash)}>In PDF</button>
                </div>
              ) }
            ]}
            rows={stockOuts}
            empty={<EmptyState text="Chưa có yêu cầu xuất kho." />}
          />
        </div>
      )}

      {tab === 'shipping' && (
        <div className="card">
          <h3>Lập Phiếu Vận chuyển & Giao nhận POD (ShpShippingNote)</h3>
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try {
              await api.post('/api/v1/pppt/shipping-notes', {
                refType: shForm.refType, refDocNo: shForm.refDocNo, warehouseCode: shForm.warehouseCode,
                shipMethodCode: shForm.shipMethodCode, destinationAddress: shForm.destinationAddress, freightFee: Number(shForm.freightFee)
              });
              flash?.(true, 'Đã lập Phiếu vận chuyển.'); load();
            } catch (err) { flash?.(false, err.message); }
          }}>
            <input placeholder="Số chứng từ gốc" value={shForm.refDocNo} onChange={e => setShForm(f => ({ ...f, refDocNo: e.target.value }))} />
            <input placeholder="Mã ĐVVC (VD: GHN)" value={shForm.shipMethodCode} onChange={e => setShForm(f => ({ ...f, shipMethodCode: e.target.value }))} />
            <input placeholder="Địa chỉ giao" value={shForm.destinationAddress} onChange={e => setShForm(f => ({ ...f, destinationAddress: e.target.value }))} />
            <input type="number" placeholder="Cước VC" value={shForm.freightFee} onChange={e => setShForm(f => ({ ...f, freightFee: e.target.value }))} />
            <button type="submit" className="btn">+ Lập Phiếu VC</button>
          </form>
          <DataTable
            columns={[
              { key: 'noteNo', label: 'Số PVC' },
              { key: 'refDocNo', label: 'Chứng từ' },
              { key: 'carrierName', label: 'Đơn vị VC' },
              { key: 'trackingNo', label: 'Mã vận đơn' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'podSignedBy', label: 'Ký POD', render: r => r.podSignedBy || '—' },
              { key: 'act', label: 'Thao tác', render: r => (
                <div className="row" style={{ gap: 6 }}>
                  {r.status === 'Created' && <button className="btn xs ghost" onClick={async () => { try { await api.post(`/api/v1/pppt/shipping-notes/${r.noteNo}/dispatch`, {}); flash?.(true, 'Đã giao ĐVVC'); load(); } catch (e) { flash?.(false, e.message); } }}>Xuất VC</button>}
                  {r.status !== 'Delivered' && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/shipping-notes/${r.noteNo}/deliver`, { podSignedBy: 'Đại diện nhận hàng' }); flash?.(true, 'Đã ký nhận POD'); load(); } catch (e) { flash?.(false, e.message); } }}>Ký POD</button>}
                  <button className="btn xs ghost" onClick={() => openVoucherPdf(`/api/v1/export/shipping-notes/${r.noteNo}/slip.pdf`, flash)}>In PDF</button>
                </div>
              ) }
            ]}
            rows={shipNotes}
            empty={<EmptyState text="Chưa có phiếu vận chuyển." />}
          />
        </div>
      )}

      {tab === 'osd' && (
        <div className="card">
          <h3>Phiếu Khiếu nại Thừa / Thiếu / Hư hỏng (OS&D Claims)</h3>
          <DataTable
            columns={[
              { key: 'claimNo', label: 'Mã OS&D' },
              { key: 'sourceType', label: 'Nguồn' },
              { key: 'refDocNo', label: 'Chứng từ' },
              { key: 'partSku', label: 'Mã SKU' },
              { key: 'claimType', label: 'Loại', render: r => <Badge text={r.claimType} /> },
              { key: 'claimQty', label: 'SL' },
              { key: 'claimValue', label: 'Giá trị', render: r => fmtMoney(r.claimValue) },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
            ]}
            rows={osds}
            empty={<EmptyState text="Chưa phát sinh khiếu nại OS&D." />}
          />
        </div>
      )}
    </div>
  );
}

// =========================================================================
// 3. CHỨNG TỪ HÓA ĐƠN MUA HÀNG (PurInvoiceDocument - 3-Way Match + AP 331)
// =========================================================================
export function PpptPurchaseInvoicePage({ setSubbarActions, flash }) {
  const [docs, setDocs] = useState([]);
  const [form, setForm] = useState({ supplierInvoiceNo: '0001829', supplierInvoiceSerial: '1C26TAA', poNo: '', grnNo: '', sku: 'PT-OIL-5W30', qty: 5, unitCost: 220000 });

  const load = useCallback(async () => {
    try { const r = await api.get('/api/v1/pppt/purchase-invoices'); setDocs(r.items || []); }
    catch (e) { flash?.(false, e.message); }
  }, [flash]);

  useEffect(() => { load(); }, [load]);
  useEffect(() => {
    setSubbarActions?.(
      <>
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('xlsx', 'Chứng từ Hóa đơn Mua hàng (PurInvoiceDocument)', ['Số CT', 'Số HĐ NCC', 'PO', 'GRN', 'Tổng tiền', 'Đối khớp 3 bên', 'Trạng thái'], docs.map(d => [d.docNo, d.supplierInvoiceNo, d.poNo, d.grnNo, d.grandTotal, d.matchStatus, d.status]), 'hoa-don-mua-hang.xlsx')}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('pdf', 'Chứng từ Hóa đơn Mua hàng', ['Số CT', 'HĐ NCC', 'PO', 'GRN', 'Tổng tiền', 'Đối khớp'], docs.map(d => [d.docNo, d.supplierInvoiceNo, d.poNo, d.grnNo, fmtMoney(d.grandTotal), d.matchStatus]), 'hoa-don-mua-hang.pdf')}>In / Tải PDF</button>
      </>
    );
  }, [docs, setSubbarActions]);

  return (
    <div>
      <PageHeader title="Chứng từ Hóa đơn Mua hàng (PurInvoiceDocument)" subtitle="Đối khớp 3 bên theo dòng PO ↔ GRN ↔ Hóa đơn NCC · Chặn ghi sổ AP 331 khi lệch" />
      <div className="card">
        <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
          e.preventDefault();
          try {
            await api.post('/api/v1/pppt/purchase-invoices', {
              supplierInvoiceNo: form.supplierInvoiceNo, supplierInvoiceSerial: form.supplierInvoiceSerial,
              poNo: form.poNo, grnNo: form.grnNo,
              lines: [{ partSku: form.sku, invoiceQty: Number(form.qty), invoiceUnitCost: Number(form.unitCost), vatRate: 8 }]
            });
            flash?.(true, 'Đã tạo Chứng từ Hóa đơn mua & chạy đối khớp 3 bên theo dòng.'); load();
          } catch (err) { flash?.(false, err.message); }
        }}>
          <input placeholder="Số HĐ NCC" value={form.supplierInvoiceNo} onChange={e => setForm(f => ({ ...f, supplierInvoiceNo: e.target.value }))} />
          <input placeholder="Số PO" value={form.poNo} onChange={e => setForm(f => ({ ...f, poNo: e.target.value }))} />
          <input placeholder="Số GRN (đã Posted)" value={form.grnNo} onChange={e => setForm(f => ({ ...f, grnNo: e.target.value }))} />
          <input placeholder="Mã SKU" value={form.sku} onChange={e => setForm(f => ({ ...f, sku: e.target.value }))} />
          <input type="number" placeholder="SL HĐ" value={form.qty} onChange={e => setForm(f => ({ ...f, qty: e.target.value }))} />
          <input type="number" placeholder="Đơn giá HĐ" value={form.unitCost} onChange={e => setForm(f => ({ ...f, unitCost: e.target.value }))} />
          <button type="submit" className="btn">+ Lập Chứng từ HĐ Mua</button>
        </form>
        <DataTable
          columns={[
            { key: 'docNo', label: 'Số CT' },
            { key: 'supplierInvoiceNo', label: 'Số HĐ NCC' },
            { key: 'poNo', label: 'Số PO' },
            { key: 'grnNo', label: 'Số GRN' },
            { key: 'grandTotal', label: 'Tổng thanh toán', render: r => fmtMoney(r.grandTotal) },
            { key: 'matchStatus', label: 'Đối khớp 3 bên', render: r => <Badge text={r.matchStatus} /> },
            { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
            { key: 'act', label: 'Ghi sổ AP', render: r => r.status !== 'Posted' ? <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/purchase-invoices/${r.docNo}/post-ap`, {}); flash?.(true, 'Đã ghi sổ AP 331 & VAT 1331'); load(); } catch (e) { flash?.(false, e.message); } }}>Ghi sổ AP 331</button> : 'Đã ghi sổ' }
          ]}
          rows={docs}
          empty={<EmptyState text="Chưa có chứng từ hóa đơn mua hàng." />}
        />
      </div>
    </div>
  );
}

// =========================================================================
// 4. BÁO GIÁ B2B + CÔNG NỢ AR THẬT + CREDIT NOTE
// =========================================================================
export function PpptQuotationsArPage({ setSubbarActions, flash }) {
  const [tab, setTab] = useState('quotes');
  const [quotes, setQuotes] = useState([]);
  const [invoices, setInvoices] = useState([]);
  const [credits, setCredits] = useState([]);
  const [qForm, setQForm] = useState({ dealerCode: 'VN001', orderType: 'VOR', sku: 'PT-OIL-5W30', qty: 5 });
  const [payForm, setPayForm] = useState({ dealerCode: 'VN001', invoiceNo: '', amount: 1000000, paymentMethod: 'BankTransfer' });

  const load = useCallback(async () => {
    try {
      const [q, i, c] = await Promise.all([
        api.get('/api/v1/pppt/quotations'),
        api.get('/api/v1/pppt/sales-invoices'),
        api.get('/api/v1/pppt/credit-notes'),
      ]);
      setQuotes(q.items || []); setInvoices(i.items || []); setCredits(c.items || []);
    } catch (e) { flash?.(false, e.message); }
  }, [flash]);

  useEffect(() => { load(); }, [load]);
  useEffect(() => {
    setSubbarActions?.(
      <>
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('xlsx', `Báo giá & Công nợ AR (${tab})`, tab === 'quotes' ? ['Số BG', 'Đại lý', 'Loại đơn', 'Bảng giá', 'Tổng tiền', 'Trạng thái'] : ['Số HĐ', 'Đơn hàng', 'Đại lý', 'Tổng tiền', 'Đã thu', 'Còn nợ', 'Quá hạn (ngày)'], tab === 'quotes' ? quotes.map(x => [x.quoteNo, x.dealerCode, x.orderType, x.priceListCode, x.grandTotal, x.status]) : invoices.map(x => [x.invoiceNo, x.orderNo, x.dealerCode, x.totalAmount, x.paidAmount, x.remaining, x.overdueDays]), `pppt-${tab}.xlsx`)}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('pdf', `Báo giá & Công nợ AR (${tab})`, tab === 'quotes' ? ['Số BG', 'Đại lý', 'Loại', 'Tổng tiền', 'Trạng thái'] : ['Số HĐ', 'Đại lý', 'Tổng tiền', 'Còn nợ', 'Quá hạn'], tab === 'quotes' ? quotes.map(x => [x.quoteNo, x.dealerCode, x.orderType, fmtMoney(x.grandTotal), x.status]) : invoices.map(x => [x.invoiceNo, x.dealerCode, fmtMoney(x.totalAmount), fmtMoney(x.remaining), `${x.overdueDays}d`]), `pppt-${tab}.pdf`)}>In / Tải PDF</button>
      </>
    );
  }, [tab, quotes, invoices, setSubbarActions]);

  return (
    <div>
      <PageHeader title="Báo giá B2B · Công nợ AR Thực tế · Credit Note" subtitle="Áp Bảng giá & Chiết khấu theo bậc · Chặn xuất khi quá hạn AR · Phiếu thu 112/131" />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'quotes', label: `Báo giá B2B (${quotes.length})` },
        { value: 'ar', label: `Hóa đơn & Thu nợ AR (${invoices.length})` },
        { value: 'cn', label: `Credit Note RMA (${credits.length})` },
      ]} />

      {tab === 'quotes' && (
        <div className="card">
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try {
              await api.post('/api/v1/pppt/quotations', { dealerCode: qForm.dealerCode, orderType: qForm.orderType, validDays: 15, lines: [{ sku: qForm.sku, qty: Number(qForm.qty) }] });
              flash?.(true, 'Đã lập Báo giá B2B (tự áp bảng giá + đổi mã thay thế).'); load();
            } catch (err) { flash?.(false, err.message); }
          }}>
            <input placeholder="Mã Đại lý" value={qForm.dealerCode} onChange={e => setQForm(f => ({ ...f, dealerCode: e.target.value }))} />
            <select value={qForm.orderType} onChange={e => setQForm(f => ({ ...f, orderType: e.target.value }))}>
              <option value="Stock">Stock (Định kỳ)</option>
              <option value="VOR">VOR (Khẩn cấp)</option>
              <option value="Warranty">Warranty (Bảo hành)</option>
              <option value="Campaign">Campaign (Chiến dịch)</option>
            </select>
            <input placeholder="Mã SKU" value={qForm.sku} onChange={e => setQForm(f => ({ ...f, sku: e.target.value }))} />
            <input type="number" placeholder="SL" value={qForm.qty} onChange={e => setQForm(f => ({ ...f, qty: e.target.value }))} />
            <button type="submit" className="btn">+ Lập Báo giá</button>
          </form>
          <DataTable
            columns={[
              { key: 'quoteNo', label: 'Số Báo giá' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'orderType', label: 'Loại OEM', render: r => <Badge text={r.orderType} /> },
              { key: 'priceListCode', label: 'Bảng giá' },
              { key: 'grandTotal', label: 'Tổng sau CK', render: r => fmtMoney(r.grandTotal) },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'act', label: 'Chuyển Đơn', render: r => r.status !== 'ConvertedToOrder' ? <button className="btn xs" onClick={async () => { try { const res = await api.post(`/api/v1/pppt/quotations/${r.quoteNo}/convert`, {}); flash?.(true, `Đã chuyển thành đơn ${res.orderNo}`); load(); } catch (e) { flash?.(false, e.message); } }}>→ Tạo Đơn B2B</button> : r.convertedOrderNo }
            ]}
            rows={quotes}
            empty={<EmptyState text="Chưa có báo giá B2B." />}
          />
        </div>
      )}

      {tab === 'ar' && (
        <div className="card">
          <h3>Ghi nhận Phiếu thu Công nợ Đại lý (Nợ 112 / Có 131)</h3>
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try {
              await api.post('/api/v1/pppt/dealer-receipts', { dealerCode: payForm.dealerCode, invoiceNo: payForm.invoiceNo || null, amount: Number(payForm.amount), paymentMethod: payForm.paymentMethod });
              flash?.(true, 'Đã ghi nhận phiếu thu công nợ & cập nhật AR.'); load();
            } catch (err) { flash?.(false, err.message); }
          }}>
            <input placeholder="Mã Đại lý" value={payForm.dealerCode} onChange={e => setPayForm(f => ({ ...f, dealerCode: e.target.value }))} />
            <input placeholder="Số HĐ (tùy chọn)" value={payForm.invoiceNo} onChange={e => setPayForm(f => ({ ...f, invoiceNo: e.target.value }))} />
            <input type="number" placeholder="Số tiền thu" value={payForm.amount} onChange={e => setPayForm(f => ({ ...f, amount: e.target.value }))} />
            <button type="submit" className="btn">+ Thu công nợ</button>
          </form>
          <DataTable
            columns={[
              { key: 'invoiceNo', label: 'Số HĐ AR' },
              { key: 'orderNo', label: 'Đơn hàng' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'totalAmount', label: 'Tổng tiền', render: r => fmtMoney(r.totalAmount) },
              { key: 'paidAmount', label: 'Đã thu', render: r => fmtMoney(r.paidAmount) },
              { key: 'remaining', label: 'Còn nợ', render: r => fmtMoney(r.remaining) },
              { key: 'overdueDays', label: 'Quá hạn', render: r => r.overdueDays > 0 ? <Badge text={`${r.overdueDays} ngày`} /> : 'Trong hạn' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
            ]}
            rows={invoices}
            empty={<EmptyState text="Chưa phát sinh hóa đơn AR." />}
          />
        </div>
      )}

      {tab === 'cn' && (
        <div className="card">
          <DataTable
            columns={[
              { key: 'creditNoteNo', label: 'Số Credit Note' },
              { key: 'rmaNo', label: 'Số RMA' },
              { key: 'orderNo', label: 'Đơn gốc' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'amount', label: 'Giá trị giảm trừ', render: r => fmtMoney(r.amount) },
              { key: 'issuedBy', label: 'Người lập' },
            ]}
            rows={credits}
            empty={<EmptyState text="Chưa có Credit Note." />}
          />
        </div>
      )}
    </div>
  );
}

// =========================================================================
// 5. KẾ TOÁN KHO (KHÓA KỲ, GL) & 4 BÁO CÁO PPPT THẬT (BO, OTIF GRN, ORD)
// =========================================================================
export function PpptAccountingBoPage({ setSubbarActions, flash }) {
  const [tab, setTab] = useState('periods');
  const [periods, setPeriods] = useState([]);
  const [journals, setJournals] = useState([]);
  const [boDist, setBoDist] = useState([]);
  const [otif, setOtif] = useState([]);
  const [periodYm, setPeriodYm] = useState(new Date().toISOString().slice(0, 7));

  const load = useCallback(async () => {
    try {
      const [p, j, bo, sup] = await Promise.all([
        api.get('/api/v1/pppt/accounting/periods'),
        api.get('/api/v1/pppt/accounting/journals'),
        api.get('/api/v1/pppt/reports/distribution-bo'),
        api.get('/api/v1/pppt/reports/ability-supply-prd'),
      ]);
      setPeriods(p.items || []); setJournals(j.items || []); setBoDist(bo.items || []); setOtif(sup.items || []);
    } catch (e) { flash?.(false, e.message); }
  }, [flash]);

  useEffect(() => { load(); }, [load]);
  useEffect(() => {
    setSubbarActions?.(
      <>
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('xlsx', `Kế toán Kho & Báo cáo PPPT (${tab})`, tab === 'journals' ? ['Số BT', 'Kỳ', 'Loại', 'Chứng từ', 'Nợ', 'Có', 'Số tiền', 'Diễn giải'] : tab === 'bo' ? ['Đơn hàng', 'Đại lý', 'Loại OEM', 'SKU', 'YC', 'Đã phân bổ', 'Còn BO', 'Trạng thái'] : ['Mã NCC', 'Tên NCC', 'Số PO', 'GRN Posted', 'OTIF thật %', 'Fill Rate %', 'Chất lượng %'], tab === 'journals' ? journals.map(x => [x.journalNo, x.periodYm, x.refType, x.refNo, x.debitAccount, x.creditAccount, x.amount, x.description]) : tab === 'bo' ? boDist.map(x => [x.orderNo, x.dealerCode, x.orderType, x.partSku, x.requestedQty, x.allocatedQty, x.remainingQty, x.status]) : otif.map(x => [x.code, x.name, x.poCount, x.grnPostedCount, x.realOnTimePct, x.fillRatePct, x.qualityPct]), `pppt-${tab}.xlsx`)}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('pdf', `Kế toán Kho & Báo cáo PPPT (${tab})`, tab === 'journals' ? ['Số BT', 'Kỳ', 'Chứng từ', 'Nợ', 'Có', 'Số tiền'] : tab === 'bo' ? ['Đơn hàng', 'Đại lý', 'Loại', 'SKU', 'Còn BO', 'Trạng thái'] : ['Mã NCC', 'Tên NCC', 'GRN', 'OTIF %', 'Fill %'], tab === 'journals' ? journals.map(x => [x.journalNo, x.periodYm, x.refNo, x.debitAccount, x.creditAccount, fmtMoney(x.amount)]) : tab === 'bo' ? boDist.map(x => [x.orderNo, x.dealerCode, x.orderType, x.partSku, x.remainingQty, x.status]) : otif.map(x => [x.code, x.name, x.grnPostedCount, `${x.realOnTimePct}%`, `${x.fillRatePct}%`]), `pppt-${tab}.pdf`)}>In / Tải PDF</button>
      </>
    );
  }, [tab, journals, boDist, otif, setSubbarActions]);

  return (
    <div>
      <PageHeader title="Kế toán Kho (Khóa kỳ · Bút toán GL) & Báo cáo PPPT" subtitle="Khóa kỳ chụp Snapshot NXT · Bút toán tự động 156/632/131/331/511/3331 · RptDistributionBO · RptAbilitySupplyPrd (OTIF GRN thật)" />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'periods', label: `Khóa kỳ Kho (${periods.length})` },
        { value: 'journals', label: `Bút toán GL (${journals.length})` },
        { value: 'bo', label: `Phân bổ Backorder (${boDist.length})` },
        { value: 'otif', label: `Đáp ứng NCC (GRN thật)` },
      ]} />

      {tab === 'periods' && (
        <div className="card">
          <div className="row" style={{ gap: 8, marginBottom: 14 }}>
            <input style={{ maxWidth: 160 }} value={periodYm} onChange={e => setPeriodYm(e.target.value)} placeholder="YYYY-MM" />
            <button className="btn" onClick={async () => { try { const r = await api.post('/api/v1/pppt/accounting/periods/close', { periodYm }); flash?.(true, `Đã khóa kỳ ${r.periodYm} (${r.snapshotCount} snapshot tồn kho).`); load(); } catch (e) { flash?.(false, e.message); } }}>🔒 Khóa kỳ & Chụp Snapshot</button>
            <button className="btn ghost" onClick={async () => { try { await api.post('/api/v1/pppt/accounting/periods/reopen', { periodYm }); flash?.(true, `Đã mở lại kỳ ${periodYm}.`); load(); } catch (e) { flash?.(false, e.message); } }}>🔓 Mở lại kỳ</button>
          </div>
          <DataTable
            columns={[
              { key: 'periodYm', label: 'Kỳ kế toán' },
              { key: 'isClosed', label: 'Trạng thái', render: r => <Badge text={r.isClosed ? 'ĐÃ KHÓA' : 'ĐANG MỞ'} /> },
              { key: 'closedBy', label: 'Người khóa', render: r => r.closedBy || '—' },
              { key: 'closedAt', label: 'Thời điểm khóa', render: r => r.closedAt ? fmtDate(r.closedAt) : '—' },
            ]}
            rows={periods}
          />
        </div>
      )}

      {tab === 'journals' && (
        <div className="card">
          <DataTable
            columns={[
              { key: 'journalNo', label: 'Số bút toán' },
              { key: 'periodYm', label: 'Kỳ' },
              { key: 'refType', label: 'Nghiệp vụ' },
              { key: 'refNo', label: 'Chứng từ' },
              { key: 'debitAccount', label: 'TK Nợ' },
              { key: 'creditAccount', label: 'TK Có' },
              { key: 'amount', label: 'Số tiền', render: r => fmtMoney(r.amount) },
              { key: 'description', label: 'Diễn giải' },
            ]}
            rows={journals}
            empty={<EmptyState text="Chưa có bút toán GL." />}
          />
        </div>
      )}

      {tab === 'bo' && (
        <div className="card">
          <DataTable
            columns={[
              { key: 'orderNo', label: 'Đơn hàng' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'orderType', label: 'Loại OEM', render: r => <Badge text={r.orderType} /> },
              { key: 'partSku', label: 'Mã SKU' },
              { key: 'requestedQty', label: 'SL Đặt BO' },
              { key: 'allocatedQty', label: 'Đã phân bổ' },
              { key: 'remainingQty', label: 'Còn thiếu' },
              { key: 'allocatedByGrnNo', label: 'GRN cấp bù', render: r => r.allocatedByGrnNo || '—' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
            ]}
            rows={boDist}
            empty={<EmptyState text="Hiện không có dòng Backorder mở." />}
          />
        </div>
      )}

      {tab === 'otif' && (
        <div className="card">
          <DataTable
            columns={[
              { key: 'code', label: 'Mã NCC' },
              { key: 'name', label: 'Nhà cung cấp' },
              { key: 'poCount', label: 'Số PO' },
              { key: 'grnPostedCount', label: 'GRN đã nhập' },
              { key: 'realOnTimePct', label: 'OTIF thật (%)', render: r => `${r.realOnTimePct}%` },
              { key: 'fillRatePct', label: 'Fill Rate (%)', render: r => `${r.fillRatePct}%` },
              { key: 'qualityPct', label: 'Đạt IQC (%)', render: r => `${r.qualityPct}%` },
            ]}
            rows={otif}
          />
        </div>
      )}
    </div>
  );
}

// =========================================================================
// 6. DANH MỤC PPPT & PHÂN QUYỀN KHO (MstUserMapInventory, CKS, OSQInvoice)
// =========================================================================
export function PpptMastersSecurityPage({ setSubbarActions, flash }) {
  const [data, setData] = useState(null);
  const [tab, setTab] = useState('scopes');
  const [scopeForm, setScopeForm] = useState({ userEmail: 'nhanvien.kho@vinacore.vn', fullName: 'Nhân viên Kho HN', warehouseCode: 'KHO-PT01', role: 'Staff', canApprove: false });

  const load = useCallback(async () => {
    try { setData(await api.get('/api/v1/pppt/masters')); }
    catch (e) { flash?.(false, e.message); }
  }, [flash]);

  useEffect(() => { load(); }, [load]);
  // Configuration/Security screen: NO global export buttons needed
  useEffect(() => { setSubbarActions?.(null); }, [setSubbarActions]);

  if (!data) return <div className="card">Đang tải danh mục PPPT...</div>;

  return (
    <div>
      <PageHeader title="Phân quyền Kho & Danh mục Chuẩn PPPT" subtitle="MstUserMapInventory · MstInventoryType · MstInventoryLevelType · MstChannel · MstStockOutOrderType · MstOrgCKS · MstSysConfigOSQInvoice" />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'scopes', label: `Phân quyền Kho (${data.userScopes?.length || 0})` },
        { value: 'types', label: `Loại & Cấp kho` },
        { value: 'channels', label: `Kênh & Loại XK` },
        { value: 'cks', label: `Chữ ký số & HĐĐT` },
      ]} />

      {tab === 'scopes' && (
        <div className="card">
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try { await api.post('/api/v1/pppt/user-warehouses', scopeForm); flash?.(true, 'Đã lưu phân quyền tầm nhìn kho.'); load(); }
            catch (err) { flash?.(false, err.message); }
          }}>
            <input placeholder="Email người dùng" value={scopeForm.userEmail} onChange={e => setScopeForm(f => ({ ...f, userEmail: e.target.value }))} />
            <input placeholder="Họ tên" value={scopeForm.fullName} onChange={e => setScopeForm(f => ({ ...f, fullName: e.target.value }))} />
            <input placeholder="Kho (* = tất cả)" value={scopeForm.warehouseCode} onChange={e => setScopeForm(f => ({ ...f, warehouseCode: e.target.value }))} />
            <select value={scopeForm.role} onChange={e => setScopeForm(f => ({ ...f, role: e.target.value }))}>
              <option value="Staff">Staff</option>
              <option value="WarehouseManager">WarehouseManager</option>
              <option value="PurchasingManager">PurchasingManager</option>
              <option value="SalesManager">SalesManager</option>
              <option value="ChiefAccountant">ChiefAccountant</option>
              <option value="Admin">Admin</option>
            </select>
            <label style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <input type="checkbox" checked={scopeForm.canApprove} onChange={e => setScopeForm(f => ({ ...f, canApprove: e.target.checked }))} /> Quyền duyệt
            </label>
            <button type="submit" className="btn">+ Lưu phân quyền</button>
          </form>
          <DataTable
            columns={[
              { key: 'userEmail', label: 'Email' },
              { key: 'fullName', label: 'Họ tên' },
              { key: 'warehouseCode', label: 'Kho phụ trách' },
              { key: 'role', label: 'Vai trò', render: r => <Badge text={r.role} /> },
              { key: 'canApprove', label: 'Duyệt chứng từ', render: r => r.canApprove ? 'Có' : 'Không' },
              { key: 'maxOverrideAmount', label: 'Hạn mức Override', render: r => fmtMoney(r.maxOverrideAmount) },
            ]}
            rows={data.userScopes || []}
          />
        </div>
      )}

      {tab === 'types' && (
        <div className="card">
          <h3>MstInventoryType (Loại kho)</h3>
          <DataTable columns={[{ key: 'code', label: 'Mã' }, { key: 'name', label: 'Tên loại kho' }, { key: 'description', label: 'Mô tả' }, { key: 'allowOutboundSale', label: 'Cho xuất bán', render: r => r.allowOutboundSale ? 'Có' : 'Không' }]} rows={data.invTypes || []} />
          <h3 style={{ marginTop: 18 }}>MstInventoryLevelType (Cấp kho)</h3>
          <DataTable columns={[{ key: 'code', label: 'Mã cấp' }, { key: 'name', label: 'Tên cấp kho' }, { key: 'levelOrder', label: 'Thứ bậc' }, { key: 'description', label: 'Mô tả' }]} rows={data.invLevels || []} />
        </div>
      )}

      {tab === 'channels' && (
        <div className="card">
          <h3>MstChannel (Kênh bán hàng)</h3>
          <DataTable columns={[{ key: 'code', label: 'Mã kênh' }, { key: 'name', label: 'Tên kênh' }, { key: 'defaultDiscountPct', label: 'CK mặc định (%)', render: r => `${r.defaultDiscountPct}%` }, { key: 'priceListCode', label: 'Bảng giá' }]} rows={data.channels || []} />
          <h3 style={{ marginTop: 18 }}>MstStockOutOrderType (Loại Yêu cầu xuất kho)</h3>
          <DataTable columns={[{ key: 'code', label: 'Mã loại' }, { key: 'name', label: 'Tên loại XK' }, { key: 'defaultDebitAccount', label: 'TK Nợ mặc định' }, { key: 'requiresApproval', label: 'Cần duyệt', render: r => r.requiresApproval ? 'Có' : 'Không' }]} rows={data.stockOutTypes || []} />
        </div>
      )}

      {tab === 'cks' && (
        <div className="card">
          <h3>MstOrgCKS (Chữ ký số Đơn vị)</h3>
          <DataTable columns={[{ key: 'certCode', label: 'Mã CKS' }, { key: 'serialNumber', label: 'Serial Number' }, { key: 'taxCode', label: 'MST' }, { key: 'issuerCa', label: 'Nhà cung cấp CA' }, { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> }]} rows={data.certs || []} />
          <h3 style={{ marginTop: 18 }}>MstSysConfigOSQInvoice (Cấu hình HĐĐT)</h3>
          {data.einvConfig && (
            <div className="grid-2" style={{ gap: 10 }}>
              <div><strong>MST Bên bán:</strong> {data.einvConfig.sellerTaxCode}</div>
              <div><strong>Đơn vị:</strong> {data.einvConfig.sellerName}</div>
              <div><strong>Mẫu số / Ký hiệu:</strong> {data.einvConfig.invoiceFormNo}{data.einvConfig.invoiceSerial}</div>
              <div><strong>Nhà cung cấp:</strong> {data.einvConfig.providerName}</div>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
