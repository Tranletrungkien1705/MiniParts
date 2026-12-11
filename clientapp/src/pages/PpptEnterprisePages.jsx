import React, { useCallback, useEffect, useState } from 'react';
import { api, downloadTableExport, fmtDate, fmtMoney, viStatus } from '../api';
import { StatusBadge, rd } from '../components/UiComponents';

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
            <tr key={r.id || r.requestNo || r.orderNo || r.noteNo || r.docNo || r.quoteNo || r.invoiceNo || r.journalNo || r.tid || idx} {...rd(r)}>
              {columns.map((c) => <td key={c.key}>{c.render ? c.render(r) : (r[c.key] ?? '—')}</td>)}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function openVoucherPdf(url, flash) {
  const fileName = url.split('/').pop() || 'phieu-in.pdf';
  if (typeof window !== 'undefined' && typeof window.__VINACORE_OPEN_PDF_PREVIEW__ === 'function') {
    window.__VINACORE_OPEN_PDF_PREVIEW__({ url, title: fileName, fileName, revokeOnClose: false });
    flash?.(true, 'Đang mở xem trước phiếu in PDF tiếng Việt...');
    return;
  }
  window.open(url, '_blank', 'noopener,noreferrer');
  flash?.(true, 'Đang mở phiếu in PDF tiếng Việt...');
}

// =========================================================================
// 1. QUẢN TRỊ GIÁ BÁN & ĐỒNG BỘ BẢNG GIÁ TỰ ĐỘNG
// =========================================================================
export function PpptPricingWorkflowPage({ setSubbarActions, flash }) {
  const [tab, setTab] = useState('change');
  const [changeReqs, setChangeReqs] = useState([]);
  const [quoteReqs, setQuoteReqs] = useState([]);
  const [jobRuns, setJobRuns] = useState([]);
  const [busy, setBusy] = useState(false);

  const [changeForm, setChangeForm] = useState({ priceListCode: 'BG-DL-TIER1', channelCode: 'DEALER_B2B', reason: 'Cập nhật giá phụ tùng quý mới', sku: 'PT-OIL-5W30', newPrice: 360000, vatRate: 8 });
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
            ? changeReqs.map(r => [r.requestNo, r.priceListCode, r.channelCode, viStatus(r.status), r.createdBy, r.approvedBy || '-', fmtDate(r.createdAt)])
            : tab === 'quote'
              ? quoteReqs.map(r => [r.requestNo, r.dealerCode, viStatus(r.status), r.createdBy, r.level1ApprovedBy || '-', r.level2ApprovedBy || '-', fmtDate(r.createdAt)])
              : jobRuns.map(j => [j.tid, j.triggeredBy, viStatus(j.overallStatus), `${viStatus(j.block1InactiveStatus)} (${j.block1Count})`, `${viStatus(j.block2ActiveStatus)} (${j.block2Count})`, `${viStatus(j.block3SendDmsStatus)} (${j.block3Count})`, viStatus(j.block4SendMailStatus)]);
          const cols = tab === 'change'
            ? ['Số đề nghị', 'Bảng giá', 'Kênh bán', 'Trạng thái', 'Người lập', 'Người duyệt', 'Ngày tạo']
            : tab === 'quote'
              ? ['Số yêu cầu', 'Đại lý', 'Trạng thái', 'Người lập', 'Duyệt cấp 1', 'Duyệt cấp 2', 'Ngày tạo']
              : ['Mã phiên chạy', 'Kích hoạt bởi', 'Kết quả', 'Bước 1: Ngừng hiệu lực', 'Bước 2: Kích hoạt giá', 'Bước 3: Đồng bộ hệ thống', 'Bước 4: Gửi thư thông báo'];
          return downloadTableExport('xlsx', `Quản trị giá bán - ${tab}`, cols, rows);
        }}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'change'
            ? changeReqs.map(r => [r.requestNo, r.priceListCode, viStatus(r.status), r.createdBy, r.approvedBy || '-'])
            : tab === 'quote'
              ? quoteReqs.map(r => [r.requestNo, r.dealerCode, viStatus(r.status), r.level1ApprovedBy || '-', r.level2ApprovedBy || '-'])
              : jobRuns.map(j => [j.tid, viStatus(j.overallStatus), viStatus(j.block1InactiveStatus), viStatus(j.block2ActiveStatus), viStatus(j.block3SendDmsStatus), viStatus(j.block4SendMailStatus)]);
          const cols = tab === 'change' ? ['Số đề nghị', 'Bảng giá', 'Trạng thái', 'Người lập', 'Người duyệt']
            : tab === 'quote' ? ['Số yêu cầu', 'Đại lý', 'Trạng thái', 'Duyệt cấp 1', 'Duyệt cấp 2']
              : ['Mã phiên', 'Kết quả', 'Bước 1', 'Bước 2', 'Bước 3', 'Bước 4'];
          return downloadTableExport('pdf', `Quản trị giá bán - ${tab}`, cols, rows);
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
      flash?.(true, 'Đã lập đề nghị đổi giá bán.');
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
      flash?.(true, 'Đã lập đề nghị cung cấp giá 2 cấp.');
      await load();
    } catch (err) { flash?.(false, err.message); } finally { setBusy(false); }
  }

  async function runPriceSyncJob() {
    setBusy(true);
    try {
      const r = await api.post('/api/v1/pppt/jobs/price-sync/run', { triggeredBy: 'Thủ công trên giao diện' });
      flash?.(true, `Tiến trình đồng bộ giá 4 bước hoàn tất: ${viStatus(r.overallStatus)} (Mã phiên ${r.tid}).`);
      await load();
    } catch (err) { flash?.(false, err.message); } finally { setBusy(false); }
  }

  return (
    <div>
      <PageHeader
        title="Quản trị giá bán & Đồng bộ bảng giá tự động"
        subtitle="Đề nghị đổi giá bán · Đề nghị cung cấp giá duyệt 2 cấp (người lập khác người duyệt) · Tiến trình đồng bộ bảng giá 4 bước"
      />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'change', label: `Đề nghị đổi giá (${changeReqs.length})` },
        { value: 'quote', label: `Đề nghị cung cấp giá 2 cấp (${quoteReqs.length})` },
        { value: 'job', label: `Tiến trình đồng bộ giá (${jobRuns.length})` },
      ]} />

      {tab === 'change' && (
        <div className="card">
          <h3>Lập đề nghị đổi giá bán</h3>
          <form onSubmit={createChangeReq} className="form-grid" style={{ marginBottom: 14 }}>
            <input placeholder="Mã bảng giá" value={changeForm.priceListCode} onChange={e => setChangeForm(f => ({ ...f, priceListCode: e.target.value }))} />
            <input placeholder="Mã phụ tùng" value={changeForm.sku} onChange={e => setChangeForm(f => ({ ...f, sku: e.target.value }))} />
            <input type="number" placeholder="Giá trước thuế GTGT" value={changeForm.newPrice} onChange={e => setChangeForm(f => ({ ...f, newPrice: e.target.value }))} />
            <input placeholder="Lý do đổi giá" value={changeForm.reason} onChange={e => setChangeForm(f => ({ ...f, reason: e.target.value }))} />
            <button type="submit" className="btn" disabled={busy}>+ Lập đề nghị</button>
          </form>
          <DataTable
            columns={[
              { key: 'requestNo', label: 'Số đề nghị' },
              { key: 'priceListCode', label: 'Bảng giá' },
              { key: 'reason', label: 'Lý do' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'createdBy', label: 'Người lập' },
              { key: 'approvedBy', label: 'Người duyệt', render: r => r.approvedBy || '—' },
              { key: 'act', label: 'Thao tác', render: r => (
                <div className="row" style={{ gap: 6 }}>
                  {r.status === 'Draft' && <button className="btn xs ghost" onClick={async () => { try { await api.post(`/api/v1/pppt/price-change-requests/${r.requestNo}/submit`, {}); flash?.(true, 'Đã gửi duyệt đề nghị đổi giá.'); load(); } catch (e) { flash?.(false, e.message); } }}>Gửi duyệt</button>}
                  {(r.status === 'Draft' || r.status === 'Submitted') && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/price-change-requests/${r.requestNo}/approve`, { approve: true }); flash?.(true, 'Đã duyệt và cập nhật giá bán.'); load(); } catch (e) { flash?.(false, e.message); } }}>Duyệt & áp giá</button>}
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
          <h3>Lập đề nghị cung cấp giá — Duyệt 2 cấp</h3>
          <form onSubmit={createQuoteReq} className="form-grid" style={{ marginBottom: 14 }}>
            <input placeholder="Mã đại lý" value={quoteForm.dealerCode} onChange={e => setQuoteForm(f => ({ ...f, dealerCode: e.target.value }))} />
            <input placeholder="Mã phụ tùng" value={quoteForm.sku} onChange={e => setQuoteForm(f => ({ ...f, sku: e.target.value }))} />
            <input type="number" placeholder="Số lượng" value={quoteForm.qty} onChange={e => setQuoteForm(f => ({ ...f, qty: e.target.value }))} />
            <input type="number" placeholder="Giá đề xuất" value={quoteForm.proposedPrice} onChange={e => setQuoteForm(f => ({ ...f, proposedPrice: e.target.value }))} />
            <input placeholder="Mục đích" value={quoteForm.purpose} onChange={e => setQuoteForm(f => ({ ...f, purpose: e.target.value }))} />
            <button type="submit" className="btn" disabled={busy}>+ Lập yêu cầu giá</button>
          </form>
          <DataTable
            columns={[
              { key: 'requestNo', label: 'Số yêu cầu' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'purpose', label: 'Mục đích' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'level1ApprovedBy', label: 'Duyệt cấp 1', render: r => r.level1ApprovedBy || '—' },
              { key: 'level2ApprovedBy', label: 'Duyệt cấp 2', render: r => r.level2ApprovedBy || '—' },
              { key: 'act', label: 'Thao tác', render: r => (
                <div className="row" style={{ gap: 6 }}>
                  {(r.status === 'Draft' || r.status === 'Submitted') && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/price-quote-requests/${r.requestNo}/approve-l1`, { approve: true }); flash?.(true, 'Đã duyệt cấp 1.'); load(); } catch (e) { flash?.(false, e.message); } }}>Duyệt cấp 1</button>}
                  {r.status === 'Level1Approved' && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/price-quote-requests/${r.requestNo}/approve-l2`, { approve: true }); flash?.(true, 'Đã duyệt cấp 2 và ban hành giá.'); load(); } catch (e) { flash?.(false, e.message); } }}>Duyệt cấp 2</button>}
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
              <h3 style={{ margin: 0 }}>Tiến trình đồng bộ bảng giá tự động (4 bước độc lập · Thử lại tối đa 3 lần)</h3>
              <p className="muted" style={{ margin: '4px 0 0' }}>Bước 1: Ngừng hiệu lực giá cũ → Bước 2: Kích hoạt giá mới → Bước 3: Đồng bộ hệ thống đại lý → Bước 4: Gửi thư thông báo</p>
            </div>
            <button type="button" className="btn" disabled={busy} onClick={runPriceSyncJob}>▶ Chạy đồng bộ ngay</button>
          </div>
          <DataTable
            columns={[
              { key: 'tid', label: 'Mã phiên chạy' },
              { key: 'triggeredBy', label: 'Kích hoạt bởi' },
              { key: 'overallStatus', label: 'Trạng thái', render: r => <Badge text={r.overallStatus} /> },
              { key: 'b1', label: 'Bước 1: Ngừng hiệu lực', render: r => `${viStatus(r.block1InactiveStatus)} (${r.block1Count})` },
              { key: 'b2', label: 'Bước 2: Kích hoạt giá', render: r => `${viStatus(r.block2ActiveStatus)} (${r.block2Count})` },
              { key: 'b3', label: 'Bước 3: Đồng bộ hệ thống', render: r => `${viStatus(r.block3SendDmsStatus)} (${r.block3Count})` },
              { key: 'b4', label: 'Bước 4: Gửi thông báo', render: r => viStatus(r.block4SendMailStatus) },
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
// 2. KHO & VẬN CHUYỂN: Yêu cầu xuất kho · Phiếu vận chuyển · Khiếu nại thừa/thiếu/hư hỏng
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
            ? stockOuts.map(r => [r.orderNo, r.orderTypeCode, r.warehouseCode, r.receiverName, viStatus(r.status), r.totalCost])
            : tab === 'shipping'
              ? shipNotes.map(r => [r.noteNo, r.refDocNo, r.carrierName, r.trackingNo, viStatus(r.status), r.podSignedBy || '-'])
              : osds.map(r => [r.claimNo, r.sourceType, r.refDocNo, r.partSku, viStatus(r.claimType), r.claimQty, r.claimValue, viStatus(r.status)]);
          const cols = tab === 'stockout' ? ['Số phiếu', 'Loại xuất kho', 'Kho', 'Người nhận', 'Trạng thái', 'Giá vốn']
            : tab === 'shipping' ? ['Số phiếu vận chuyển', 'Chứng từ gốc', 'Đơn vị vận chuyển', 'Mã vận đơn', 'Trạng thái', 'Xác nhận đã giao hàng']
              : ['Mã khiếu nại', 'Nguồn', 'Chứng từ', 'Mã phụ tùng', 'Loại sai lệch', 'Số lượng', 'Giá trị', 'Trạng thái'];
          return downloadTableExport('xlsx', `Kho và Vận chuyển (${tab})`, cols, rows);
        }}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => {
          const rows = tab === 'stockout'
            ? stockOuts.map(r => [r.orderNo, r.orderTypeCode, r.warehouseCode, viStatus(r.status), fmtMoney(r.totalCost)])
            : tab === 'shipping'
              ? shipNotes.map(r => [r.noteNo, r.refDocNo, r.trackingNo, viStatus(r.status), r.podSignedBy || '-'])
              : osds.map(r => [r.claimNo, r.refDocNo, r.partSku, viStatus(r.claimType), r.claimQty, viStatus(r.status)]);
          const cols = tab === 'stockout' ? ['Số phiếu', 'Loại', 'Kho', 'Trạng thái', 'Giá vốn']
            : tab === 'shipping' ? ['Số phiếu vận chuyển', 'Chứng từ', 'Vận đơn', 'Trạng thái', 'Người nhận hàng']
              : ['Mã khiếu nại', 'Chứng từ', 'Mã phụ tùng', 'Loại', 'Số lượng', 'Trạng thái'];
          return downloadTableExport('pdf', `Kho và Vận chuyển (${tab})`, cols, rows);
        }}>In / Tải PDF</button>
      </>
    );
  }, [tab, stockOuts, shipNotes, osds, setSubbarActions]);

  return (
    <div>
      <PageHeader
        title="Yêu cầu xuất kho · Phiếu vận chuyển · Khiếu nại thừa/thiếu/hư hỏng"
        subtitle="Lập lệnh xuất kho · Theo dõi vận chuyển & xác nhận đã giao hàng · Xử lý khiếu nại thừa/thiếu/hư hỏng"
      />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'stockout', label: `Yêu cầu xuất kho (${stockOuts.length})` },
        { value: 'shipping', label: `Phiếu vận chuyển (${shipNotes.length})` },
        { value: 'osd', label: `Khiếu nại thừa/thiếu/hư hỏng (${osds.length})` },
      ]} />

      {tab === 'stockout' && (
        <div className="card">
          <h3>Tạo yêu cầu xuất kho</h3>
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try {
              await api.post('/api/v1/pppt/stock-out-orders', {
                orderTypeCode: soForm.orderTypeCode, warehouseCode: soForm.warehouseCode, receiverName: soForm.receiverName,
                lines: [{ partSku: soForm.sku, requestedQty: Number(soForm.qty) }]
              });
              flash?.(true, 'Đã tạo yêu cầu xuất kho.'); load();
            } catch (err) { flash?.(false, err.message); }
          }}>
            <select value={soForm.orderTypeCode} onChange={e => setSoForm(f => ({ ...f, orderTypeCode: e.target.value }))}>
              <option value="XK-BAN">XK-BAN · Xuất bán sỉ đại lý</option>
              <option value="XK-XUONG">XK-XUONG · Xuất phiếu sửa chữa xưởng</option>
              <option value="XK-BH">XK-BH · Xuất bảo hành</option>
              <option value="XK-NOIBO">XK-NOIBO · Xuất nội bộ</option>
              <option value="XK-HUY">XK-HUY · Xuất hủy / thanh lý</option>
            </select>
            <input placeholder="Mã kho" value={soForm.warehouseCode} onChange={e => setSoForm(f => ({ ...f, warehouseCode: e.target.value }))} />
            <input placeholder="Người nhận" value={soForm.receiverName} onChange={e => setSoForm(f => ({ ...f, receiverName: e.target.value }))} />
            <input placeholder="Mã phụ tùng" value={soForm.sku} onChange={e => setSoForm(f => ({ ...f, sku: e.target.value }))} />
            <input type="number" placeholder="Số lượng" value={soForm.qty} onChange={e => setSoForm(f => ({ ...f, qty: e.target.value }))} />
            <button type="submit" className="btn">+ Lập phiếu xuất kho</button>
          </form>
          <DataTable
            columns={[
              { key: 'orderNo', label: 'Số phiếu' },
              { key: 'orderTypeCode', label: 'Loại xuất kho' },
              { key: 'warehouseCode', label: 'Kho' },
              { key: 'receiverName', label: 'Người nhận' },
              { key: 'totalCost', label: 'Giá vốn', render: r => fmtMoney(r.totalCost) },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'act', label: 'Thao tác', render: r => (
                <div className="row" style={{ gap: 6 }}>
                  {r.status === 'Draft' && <button className="btn xs ghost" onClick={async () => { try { await api.post(`/api/v1/pppt/stock-out-orders/${r.orderNo}/approve`, {}); flash?.(true, 'Đã duyệt phiếu xuất kho.'); load(); } catch (e) { flash?.(false, e.message); } }}>Duyệt</button>}
                  {r.status === 'Approved' && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/stock-out-orders/${r.orderNo}/issue`, {}); flash?.(true, 'Đã xuất kho và hạch toán sổ cái.'); load(); } catch (e) { flash?.(false, e.message); } }}>Xuất kho</button>}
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
          <h3>Lập phiếu vận chuyển & Xác nhận đã giao hàng</h3>
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try {
              await api.post('/api/v1/pppt/shipping-notes', {
                refType: shForm.refType, refDocNo: shForm.refDocNo, warehouseCode: shForm.warehouseCode,
                shipMethodCode: shForm.shipMethodCode, destinationAddress: shForm.destinationAddress, freightFee: Number(shForm.freightFee)
              });
              flash?.(true, 'Đã lập phiếu vận chuyển.'); load();
            } catch (err) { flash?.(false, err.message); }
          }}>
            <input placeholder="Số chứng từ gốc" value={shForm.refDocNo} onChange={e => setShForm(f => ({ ...f, refDocNo: e.target.value }))} />
            <input placeholder="Mã đơn vị vận chuyển (VD: GHN)" value={shForm.shipMethodCode} onChange={e => setShForm(f => ({ ...f, shipMethodCode: e.target.value }))} />
            <input placeholder="Địa chỉ giao hàng" value={shForm.destinationAddress} onChange={e => setShForm(f => ({ ...f, destinationAddress: e.target.value }))} />
            <input type="number" placeholder="Cước vận chuyển" value={shForm.freightFee} onChange={e => setShForm(f => ({ ...f, freightFee: e.target.value }))} />
            <button type="submit" className="btn">+ Lập phiếu vận chuyển</button>
          </form>
          <DataTable
            columns={[
              { key: 'noteNo', label: 'Số phiếu vận chuyển' },
              { key: 'refDocNo', label: 'Chứng từ gốc' },
              { key: 'carrierName', label: 'Đơn vị vận chuyển' },
              { key: 'trackingNo', label: 'Mã vận đơn' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'podSignedBy', label: 'Xác nhận đã giao hàng', render: r => r.podSignedBy || '—' },
              { key: 'act', label: 'Thao tác', render: r => (
                <div className="row" style={{ gap: 6 }}>
                  {r.status === 'Created' && <button className="btn xs ghost" onClick={async () => { try { await api.post(`/api/v1/pppt/shipping-notes/${r.noteNo}/dispatch`, {}); flash?.(true, 'Đã bàn giao cho đơn vị vận chuyển.'); load(); } catch (e) { flash?.(false, e.message); } }}>Giao vận chuyển</button>}
                  {r.status !== 'Delivered' && <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/shipping-notes/${r.noteNo}/deliver`, { podSignedBy: 'Đại diện nhận hàng' }); flash?.(true, 'Đã xác nhận giao hàng thành công.'); load(); } catch (e) { flash?.(false, e.message); } }}>Xác nhận đã giao</button>}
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
          <h3>Phiếu khiếu nại thừa / thiếu / hư hỏng</h3>
          <DataTable
            columns={[
              { key: 'claimNo', label: 'Mã khiếu nại' },
              { key: 'sourceType', label: 'Nguồn phát sinh' },
              { key: 'refDocNo', label: 'Chứng từ gốc' },
              { key: 'partSku', label: 'Mã phụ tùng' },
              { key: 'claimType', label: 'Loại sai lệch', render: r => <Badge text={r.claimType} /> },
              { key: 'claimQty', label: 'Số lượng' },
              { key: 'claimValue', label: 'Giá trị', render: r => fmtMoney(r.claimValue) },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
            ]}
            rows={osds}
            empty={<EmptyState text="Chưa phát sinh khiếu nại thừa/thiếu/hư hỏng." />}
          />
        </div>
      )}
    </div>
  );
}

// =========================================================================
// 3. CHỨNG TỪ HÓA ĐƠN MUA HÀNG (Đối khớp 3 bên + Công nợ phải trả nhà cung cấp)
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
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('xlsx', 'Chứng từ hóa đơn mua hàng', ['Số chứng từ', 'Số hóa đơn NCC', 'Đơn mua hàng', 'Phiếu nhập kho', 'Tổng tiền', 'Đối khớp 3 bên', 'Trạng thái'], docs.map(d => [d.docNo, d.supplierInvoiceNo, d.poNo, d.grnNo, d.grandTotal, viStatus(d.matchStatus), viStatus(d.status)]))}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('pdf', 'Chứng từ hóa đơn mua hàng', ['Số chứng từ', 'Hóa đơn NCC', 'Đơn mua hàng', 'Phiếu nhập kho', 'Tổng tiền', 'Đối khớp'], docs.map(d => [d.docNo, d.supplierInvoiceNo, d.poNo, d.grnNo, fmtMoney(d.grandTotal), viStatus(d.matchStatus)]))}>In / Tải PDF</button>
      </>
    );
  }, [docs, setSubbarActions]);

  return (
    <div>
      <PageHeader
        title="Chứng từ hóa đơn mua hàng & Đối khớp 3 bên"
        subtitle="Đối khớp 3 bên theo dòng: Đơn mua hàng ↔ Phiếu nhập kho ↔ Hóa đơn nhà cung cấp · Tự động chặn ghi sổ công nợ phải trả khi lệch số liệu"
      />
      <div className="card">
        <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
          e.preventDefault();
          try {
            await api.post('/api/v1/pppt/purchase-invoices', {
              supplierInvoiceNo: form.supplierInvoiceNo, supplierInvoiceSerial: form.supplierInvoiceSerial,
              poNo: form.poNo, grnNo: form.grnNo,
              lines: [{ partSku: form.sku, invoiceQty: Number(form.qty), invoiceUnitCost: Number(form.unitCost), vatRate: 8 }]
            });
            flash?.(true, 'Đã tạo chứng từ hóa đơn mua và chạy đối khớp 3 bên.'); load();
          } catch (err) { flash?.(false, err.message); }
        }}>
          <input placeholder="Số hóa đơn nhà cung cấp" value={form.supplierInvoiceNo} onChange={e => setForm(f => ({ ...f, supplierInvoiceNo: e.target.value }))} />
          <input placeholder="Số đơn mua hàng" value={form.poNo} onChange={e => setForm(f => ({ ...f, poNo: e.target.value }))} />
          <input placeholder="Số phiếu nhập kho (đã ghi sổ)" value={form.grnNo} onChange={e => setForm(f => ({ ...f, grnNo: e.target.value }))} />
          <input placeholder="Mã phụ tùng" value={form.sku} onChange={e => setForm(f => ({ ...f, sku: e.target.value }))} />
          <input type="number" placeholder="Số lượng trên hóa đơn" value={form.qty} onChange={e => setForm(f => ({ ...f, qty: e.target.value }))} />
          <input type="number" placeholder="Đơn giá trên hóa đơn" value={form.unitCost} onChange={e => setForm(f => ({ ...f, unitCost: e.target.value }))} />
          <button type="submit" className="btn">+ Lập chứng từ hóa đơn mua</button>
        </form>
        <DataTable
          columns={[
            { key: 'docNo', label: 'Số chứng từ' },
            { key: 'supplierInvoiceNo', label: 'Số hóa đơn NCC' },
            { key: 'poNo', label: 'Đơn mua hàng' },
            { key: 'grnNo', label: 'Phiếu nhập kho' },
            { key: 'grandTotal', label: 'Tổng thanh toán', render: r => fmtMoney(r.grandTotal) },
            { key: 'matchStatus', label: 'Đối khớp 3 bên', render: r => <Badge text={r.matchStatus} /> },
            { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
            { key: 'act', label: 'Công nợ phải trả', render: r => r.status !== 'Posted' ? <button className="btn xs" onClick={async () => { try { await api.post(`/api/v1/pppt/purchase-invoices/${r.docNo}/post-ap`, {}); flash?.(true, 'Đã ghi sổ công nợ phải trả nhà cung cấp (TK 331) và thuế đầu vào (TK 1331).'); load(); } catch (e) { flash?.(false, e.message); } }}>Ghi sổ công nợ phải trả</button> : 'Đã ghi sổ' }
          ]}
          rows={docs}
          empty={<EmptyState text="Chưa có chứng từ hóa đơn mua hàng." />}
        />
      </div>
    </div>
  );
}

// =========================================================================
// 4. BÁO GIÁ BÁN SỈ ĐẠI LÝ + CÔNG NỢ PHẢI THU ĐẠI LÝ + GIẢM TRỪ CÔNG NỢ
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
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('xlsx', `Báo giá & Công nợ phải thu đại lý (${tab})`, tab === 'quotes' ? ['Số báo giá', 'Đại lý', 'Loại đơn', 'Bảng giá', 'Tổng tiền', 'Trạng thái'] : ['Số hóa đơn', 'Đơn hàng', 'Đại lý', 'Tổng tiền', 'Đã thu', 'Còn nợ', 'Quá hạn (ngày)'], tab === 'quotes' ? quotes.map(x => [x.quoteNo, x.dealerCode, viStatus(x.orderType), x.priceListCode, x.grandTotal, viStatus(x.status)]) : invoices.map(x => [x.invoiceNo, x.orderNo, x.dealerCode, x.totalAmount, x.paidAmount, x.remaining, x.overdueDays]))}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('pdf', `Báo giá & Công nợ phải thu đại lý (${tab})`, tab === 'quotes' ? ['Số báo giá', 'Đại lý', 'Loại đơn', 'Tổng tiền', 'Trạng thái'] : ['Số hóa đơn', 'Đại lý', 'Tổng tiền', 'Còn nợ', 'Quá hạn'], tab === 'quotes' ? quotes.map(x => [x.quoteNo, x.dealerCode, viStatus(x.orderType), fmtMoney(x.grandTotal), viStatus(x.status)]) : invoices.map(x => [x.invoiceNo, x.dealerCode, fmtMoney(x.totalAmount), fmtMoney(x.remaining), `${x.overdueDays} ngày`]))}>In / Tải PDF</button>
      </>
    );
  }, [tab, quotes, invoices, setSubbarActions]);

  return (
    <div>
      <PageHeader
        title="Báo giá bán sỉ đại lý · Công nợ phải thu đại lý · Giảm trừ công nợ"
        subtitle="Tự động áp bảng giá & chiết khấu theo bậc · Chặn xuất khi quá hạn công nợ phải thu · Ghi nhận phiếu thu tiền (TK 112/131)"
      />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'quotes', label: `Báo giá bán sỉ đại lý (${quotes.length})` },
        { value: 'ar', label: `Hóa đơn & Thu công nợ phải thu (${invoices.length})` },
        { value: 'cn', label: `Phiếu trả hàng & Giảm trừ công nợ (${credits.length})` },
      ]} />

      {tab === 'quotes' && (
        <div className="card">
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try {
              await api.post('/api/v1/pppt/quotations', { dealerCode: qForm.dealerCode, orderType: qForm.orderType, validDays: 15, lines: [{ sku: qForm.sku, qty: Number(qForm.qty) }] });
              flash?.(true, 'Đã lập báo giá bán sỉ đại lý (tự áp bảng giá và cập nhật mã phụ tùng thay thế).'); load();
            } catch (err) { flash?.(false, err.message); }
          }}>
            <input placeholder="Mã đại lý" value={qForm.dealerCode} onChange={e => setQForm(f => ({ ...f, dealerCode: e.target.value }))} />
            <select value={qForm.orderType} onChange={e => setQForm(f => ({ ...f, orderType: e.target.value }))}>
              <option value="Stock">Đặt định kỳ</option>
              <option value="VOR">Khẩn cấp xe nằm xưởng</option>
              <option value="Warranty">Bảo hành chính hãng</option>
              <option value="Campaign">Chiến dịch kỹ thuật</option>
            </select>
            <input placeholder="Mã phụ tùng" value={qForm.sku} onChange={e => setQForm(f => ({ ...f, sku: e.target.value }))} />
            <input type="number" placeholder="Số lượng" value={qForm.qty} onChange={e => setQForm(f => ({ ...f, qty: e.target.value }))} />
            <button type="submit" className="btn">+ Lập báo giá</button>
          </form>
          <DataTable
            columns={[
              { key: 'quoteNo', label: 'Số báo giá' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'orderType', label: 'Loại đơn', render: r => <Badge text={r.orderType} /> },
              { key: 'priceListCode', label: 'Bảng giá' },
              { key: 'grandTotal', label: 'Tổng sau chiết khấu', render: r => fmtMoney(r.grandTotal) },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
              { key: 'act', label: 'Chuyển đơn', render: r => r.status !== 'ConvertedToOrder' ? <button className="btn xs" onClick={async () => { try { const res = await api.post(`/api/v1/pppt/quotations/${r.quoteNo}/convert`, {}); flash?.(true, `Đã chuyển thành đơn bán sỉ ${res.orderNo}`); load(); } catch (e) { flash?.(false, e.message); } }}>→ Tạo đơn bán sỉ</button> : r.convertedOrderNo }
            ]}
            rows={quotes}
            empty={<EmptyState text="Chưa có báo giá bán sỉ đại lý." />}
          />
        </div>
      )}

      {tab === 'ar' && (
        <div className="card">
          <h3>Ghi nhận phiếu thu công nợ phải thu đại lý (Nợ 112 / Có 131)</h3>
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try {
              await api.post('/api/v1/pppt/dealer-receipts', { dealerCode: payForm.dealerCode, invoiceNo: payForm.invoiceNo || null, amount: Number(payForm.amount), paymentMethod: payForm.paymentMethod });
              flash?.(true, 'Đã ghi nhận phiếu thu và cập nhật công nợ phải thu đại lý.'); load();
            } catch (err) { flash?.(false, err.message); }
          }}>
            <input placeholder="Mã đại lý" value={payForm.dealerCode} onChange={e => setPayForm(f => ({ ...f, dealerCode: e.target.value }))} />
            <input placeholder="Số hóa đơn (tùy chọn)" value={payForm.invoiceNo} onChange={e => setPayForm(f => ({ ...f, invoiceNo: e.target.value }))} />
            <input type="number" placeholder="Số tiền thu" value={payForm.amount} onChange={e => setPayForm(f => ({ ...f, amount: e.target.value }))} />
            <button type="submit" className="btn">+ Thu công nợ</button>
          </form>
          <DataTable
            columns={[
              { key: 'invoiceNo', label: 'Số hóa đơn' },
              { key: 'orderNo', label: 'Đơn hàng' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'totalAmount', label: 'Tổng tiền', render: r => fmtMoney(r.totalAmount) },
              { key: 'paidAmount', label: 'Đã thu', render: r => fmtMoney(r.paidAmount) },
              { key: 'remaining', label: 'Còn nợ', render: r => fmtMoney(r.remaining) },
              { key: 'overdueDays', label: 'Quá hạn', render: r => r.overdueDays > 0 ? <Badge text={`Quá hạn ${r.overdueDays} ngày`} /> : 'Trong hạn' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
            ]}
            rows={invoices}
            empty={<EmptyState text="Chưa phát sinh hóa đơn công nợ phải thu đại lý." />}
          />
        </div>
      )}

      {tab === 'cn' && (
        <div className="card">
          <DataTable
            columns={[
              { key: 'creditNoteNo', label: 'Số phiếu giảm trừ công nợ' },
              { key: 'rmaNo', label: 'Số phiếu trả hàng' },
              { key: 'orderNo', label: 'Đơn hàng gốc' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'amount', label: 'Giá trị giảm trừ', render: r => fmtMoney(r.amount) },
              { key: 'issuedBy', label: 'Người lập' },
            ]}
            rows={credits}
            empty={<EmptyState text="Chưa có phiếu giảm trừ công nợ." />}
          />
        </div>
      )}
    </div>
  );
}

// =========================================================================
// 5. KẾ TOÁN KHO (KHÓA KỲ, BÚT TOÁN SỔ CÁI) & BÁO CÁO CUNG ỨNG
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
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('xlsx', `Kế toán kho & Báo cáo cung ứng (${tab})`, tab === 'journals' ? ['Số bút toán', 'Kỳ', 'Nghiệp vụ', 'Chứng từ', 'TK Nợ', 'TK Có', 'Số tiền', 'Diễn giải'] : tab === 'bo' ? ['Đơn hàng', 'Đại lý', 'Loại đơn', 'Mã phụ tùng', 'Số lượng đặt thiếu', 'Đã phân bổ', 'Còn thiếu', 'Trạng thái'] : ['Mã NCC', 'Tên nhà cung cấp', 'Số đơn mua hàng', 'Phiếu nhập kho đã ghi sổ', 'Giao đúng hạn (%)', 'Tỷ lệ đáp ứng (%)', 'Đạt kiểm tra chất lượng (%)'], tab === 'journals' ? journals.map(x => [x.journalNo, x.periodYm, x.refType, x.refNo, x.debitAccount, x.creditAccount, x.amount, x.description]) : tab === 'bo' ? boDist.map(x => [x.orderNo, x.dealerCode, viStatus(x.orderType), x.partSku, x.requestedQty, x.allocatedQty, x.remainingQty, viStatus(x.status)]) : otif.map(x => [x.code, x.name, x.poCount, x.grnPostedCount, x.realOnTimePct, x.fillRatePct, x.qualityPct]))}>Xuất Excel (.xlsx)</button>
        <button type="button" className="btn ghost sm" onClick={() => downloadTableExport('pdf', `Kế toán kho & Báo cáo cung ứng (${tab})`, tab === 'journals' ? ['Số bút toán', 'Kỳ', 'Chứng từ', 'TK Nợ', 'TK Có', 'Số tiền'] : tab === 'bo' ? ['Đơn hàng', 'Đại lý', 'Loại đơn', 'Mã phụ tùng', 'Còn thiếu', 'Trạng thái'] : ['Mã NCC', 'Tên nhà cung cấp', 'Phiếu nhập kho', 'Đúng hạn (%)', 'Đáp ứng (%)'], tab === 'journals' ? journals.map(x => [x.journalNo, x.periodYm, x.refNo, x.debitAccount, x.creditAccount, fmtMoney(x.amount)]) : tab === 'bo' ? boDist.map(x => [x.orderNo, x.dealerCode, viStatus(x.orderType), x.partSku, x.remainingQty, viStatus(x.status)]) : otif.map(x => [x.code, x.name, x.grnPostedCount, `${x.realOnTimePct}%`, `${x.fillRatePct}%`]))}>In / Tải PDF</button>
      </>
    );
  }, [tab, journals, boDist, otif, setSubbarActions]);

  return (
    <div>
      <PageHeader
        title="Kế toán kho (Khóa kỳ · Bút toán sổ cái) & Báo cáo cung ứng"
        subtitle="Khóa kỳ chốt tồn kho · Bút toán tự động 156/632/131/331/511/3331 · Phân bổ hàng đặt thiếu chờ bổ sung · Hiệu suất giao hàng nhà cung cấp"
      />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'periods', label: `Khóa kỳ kho (${periods.length})` },
        { value: 'journals', label: `Bút toán sổ cái (${journals.length})` },
        { value: 'bo', label: `Hàng đặt thiếu chờ bổ sung (${boDist.length})` },
        { value: 'otif', label: 'Hiệu suất đáp ứng nhà cung cấp' },
      ]} />

      {tab === 'periods' && (
        <div className="card">
          <div className="row" style={{ gap: 8, marginBottom: 14 }}>
            <input style={{ maxWidth: 160 }} value={periodYm} onChange={e => setPeriodYm(e.target.value)} placeholder="YYYY-MM" />
            <button className="btn" onClick={async () => { try { const r = await api.post('/api/v1/pppt/accounting/periods/close', { periodYm }); flash?.(true, `Đã khóa kỳ ${r.periodYm} (${r.snapshotCount} bản ghi chốt tồn kho).`); load(); } catch (e) { flash?.(false, e.message); } }}>🔒 Khóa kỳ & Chốt tồn kho</button>
            <button className="btn ghost" onClick={async () => { try { await api.post('/api/v1/pppt/accounting/periods/reopen', { periodYm }); flash?.(true, `Đã mở lại kỳ ${periodYm}.`); load(); } catch (e) { flash?.(false, e.message); } }}>🔓 Mở lại kỳ</button>
          </div>
          <DataTable
            columns={[
              { key: 'periodYm', label: 'Kỳ kế toán' },
              { key: 'isClosed', label: 'Trạng thái', render: r => <Badge text={r.isClosed ? 'Closed' : 'Open'} /> },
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
            empty={<EmptyState text="Chưa có bút toán sổ cái." />}
          />
        </div>
      )}

      {tab === 'bo' && (
        <div className="card">
          <DataTable
            columns={[
              { key: 'orderNo', label: 'Đơn hàng' },
              { key: 'dealerCode', label: 'Đại lý' },
              { key: 'orderType', label: 'Loại đơn', render: r => <Badge text={r.orderType} /> },
              { key: 'partSku', label: 'Mã phụ tùng' },
              { key: 'requestedQty', label: 'SL đặt thiếu' },
              { key: 'allocatedQty', label: 'Đã phân bổ' },
              { key: 'remainingQty', label: 'Còn thiếu' },
              { key: 'allocatedByGrnNo', label: 'Phiếu nhập kho cấp bù', render: r => r.allocatedByGrnNo || '—' },
              { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> },
            ]}
            rows={boDist}
            empty={<EmptyState text="Hiện không có dòng hàng đặt thiếu chờ bổ sung." />}
          />
        </div>
      )}

      {tab === 'otif' && (
        <div className="card">
          <DataTable
            columns={[
              { key: 'code', label: 'Mã nhà cung cấp' },
              { key: 'name', label: 'Nhà cung cấp' },
              { key: 'poCount', label: 'Số đơn mua hàng' },
              { key: 'grnPostedCount', label: 'Phiếu nhập kho đã ghi sổ' },
              { key: 'realOnTimePct', label: 'Giao đúng hạn (%)', render: r => `${r.realOnTimePct}%` },
              { key: 'fillRatePct', label: 'Tỷ lệ đáp ứng (%)', render: r => `${r.fillRatePct}%` },
              { key: 'qualityPct', label: 'Đạt kiểm tra chất lượng (%)', render: r => `${r.qualityPct}%` },
            ]}
            rows={otif}
          />
        </div>
      )}
    </div>
  );
}

// =========================================================================
// 6. DANH MỤC HỆ THỐNG & PHÂN QUYỀN KHO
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
  useEffect(() => { setSubbarActions?.(null); }, [setSubbarActions]);

  if (!data) return <div className="card">Đang tải danh mục cấu hình...</div>;

  return (
    <div>
      <PageHeader
        title="Phân quyền kho & Danh mục cấu hình hệ thống"
        subtitle="Phân quyền nhân sự theo kho · Loại kho & cấp kho · Kênh bán hàng & loại xuất kho · Chữ ký số & cấu hình hóa đơn điện tử"
      />
      <Tabs value={tab} onChange={setTab} items={[
        { value: 'scopes', label: `Phân quyền kho (${data.userScopes?.length || 0})` },
        { value: 'types', label: 'Loại & Cấp kho' },
        { value: 'channels', label: 'Kênh bán & Loại xuất kho' },
        { value: 'cks', label: 'Chữ ký số & Hóa đơn điện tử' },
      ]} />

      {tab === 'scopes' && (
        <div className="card">
          <form className="form-grid" style={{ marginBottom: 14 }} onSubmit={async e => {
            e.preventDefault();
            try { await api.post('/api/v1/pppt/user-warehouses', scopeForm); flash?.(true, 'Đã lưu phân quyền phạm vi kho.'); load(); }
            catch (err) { flash?.(false, err.message); }
          }}>
            <input placeholder="Email người dùng" value={scopeForm.userEmail} onChange={e => setScopeForm(f => ({ ...f, userEmail: e.target.value }))} />
            <input placeholder="Họ tên" value={scopeForm.fullName} onChange={e => setScopeForm(f => ({ ...f, fullName: e.target.value }))} />
            <input placeholder="Mã kho (* = tất cả)" value={scopeForm.warehouseCode} onChange={e => setScopeForm(f => ({ ...f, warehouseCode: e.target.value }))} />
            <select value={scopeForm.role} onChange={e => setScopeForm(f => ({ ...f, role: e.target.value }))}>
              <option value="Staff">Nhân viên kho</option>
              <option value="WarehouseManager">Trưởng kho</option>
              <option value="PurchasingManager">Trưởng bộ phận mua hàng</option>
              <option value="SalesManager">Trưởng kinh doanh đại lý</option>
              <option value="ChiefAccountant">Kế toán trưởng</option>
              <option value="Admin">Quản trị hệ thống</option>
            </select>
            <label style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <input type="checkbox" checked={scopeForm.canApprove} onChange={e => setScopeForm(f => ({ ...f, canApprove: e.target.checked }))} /> Quyền duyệt chứng từ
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
              { key: 'maxOverrideAmount', label: 'Hạn mức duyệt vượt', render: r => fmtMoney(r.maxOverrideAmount) },
            ]}
            rows={data.userScopes || []}
          />
        </div>
      )}

      {tab === 'types' && (
        <div className="card">
          <h3>Danh mục loại kho</h3>
          <DataTable columns={[{ key: 'code', label: 'Mã loại' }, { key: 'name', label: 'Tên loại kho' }, { key: 'description', label: 'Mô tả' }, { key: 'allowOutboundSale', label: 'Cho xuất bán', render: r => r.allowOutboundSale ? 'Có' : 'Không' }]} rows={data.invTypes || []} />
          <h3 style={{ marginTop: 18 }}>Danh mục cấp kho</h3>
          <DataTable columns={[{ key: 'code', label: 'Mã cấp' }, { key: 'name', label: 'Tên cấp kho' }, { key: 'levelOrder', label: 'Thứ bậc' }, { key: 'description', label: 'Mô tả' }]} rows={data.invLevels || []} />
        </div>
      )}

      {tab === 'channels' && (
        <div className="card">
          <h3>Danh mục kênh bán hàng</h3>
          <DataTable columns={[{ key: 'code', label: 'Mã kênh' }, { key: 'name', label: 'Tên kênh' }, { key: 'defaultDiscountPct', label: 'Chiết khấu mặc định (%)', render: r => `${r.defaultDiscountPct}%` }, { key: 'priceListCode', label: 'Bảng giá áp dụng' }]} rows={data.channels || []} />
          <h3 style={{ marginTop: 18 }}>Danh mục loại yêu cầu xuất kho</h3>
          <DataTable columns={[{ key: 'code', label: 'Mã loại' }, { key: 'name', label: 'Tên loại xuất kho' }, { key: 'defaultDebitAccount', label: 'TK Nợ mặc định' }, { key: 'requiresApproval', label: 'Cần duyệt', render: r => r.requiresApproval ? 'Có' : 'Không' }]} rows={data.stockOutTypes || []} />
        </div>
      )}

      {tab === 'cks' && (
        <div className="card">
          <h3>Chữ ký số đơn vị</h3>
          <DataTable columns={[{ key: 'certCode', label: 'Mã chữ ký số' }, { key: 'serialNumber', label: 'Số sê-ri chứng thư' }, { key: 'taxCode', label: 'Mã số thuế' }, { key: 'issuerCa', label: 'Tổ chức cấp chứng thư' }, { key: 'status', label: 'Trạng thái', render: r => <Badge text={r.status} /> }]} rows={data.certs || []} />
          <h3 style={{ marginTop: 18 }}>Cấu hình hóa đơn điện tử (TT78)</h3>
          {data.einvConfig && (
            <div className="grid-2" style={{ gap: 10 }}>
              <div><strong>Mã số thuế bên bán:</strong> {data.einvConfig.sellerTaxCode}</div>
              <div><strong>Đơn vị phát hành:</strong> {data.einvConfig.sellerName}</div>
              <div><strong>Mẫu số / Ký hiệu:</strong> {data.einvConfig.invoiceFormNo}{data.einvConfig.invoiceSerial}</div>
              <div><strong>Đơn vị cung cấp giải pháp:</strong> {data.einvConfig.providerName}</div>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
