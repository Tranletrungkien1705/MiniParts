import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  AlertTriangle,
  ArrowLeft,
  CheckCircle2,
  ClipboardCopy,
  Download,
  FileCode2,
  FileSpreadsheet,
  FileText,
  Layers,
  Plus,
  Printer,
  RefreshCw,
  ShieldCheck,
  Trash2,
  Truck,
} from 'lucide-react';
import { api, downloadTableExport, fmtDT, fmtDate, fmtMoney, fmtNum, viStatus } from '../api';
import { StatusBadge } from '../components/UiComponents';
import { openVinaPdfPreview } from '../vinacore-ui/components/VinaTopbarHub.jsx';

const DOC_CONFIG = {
  'price-changes': {
    ns: 'pppt',
    title: 'Đề nghị đổi giá bán phụ tùng',
    shortLabel: 'Đổi giá bán',
    groupLabel: '5. Nghiệp vụ phân phối & Kế toán kho',
    listPath: '/pppt/pricing-requests?tab=change',
    listLabel: 'Quản trị giá bán',
    detailUrl: (id) => `/api/v1/pppt/price-change-requests/${encodeURIComponent(id)}`,
    createUrl: '/api/v1/pppt/price-change-requests',
    tab2Label: '2. Luồng phê duyệt & Hiệu lực bảng giá',
    tab3Label: '3. Nhật ký chứng từ & Sổ cái',
  },
  'price-quotes': {
    ns: 'pppt',
    title: 'Đề nghị cung cấp giá (Duyệt 2 cấp L1/L2)',
    shortLabel: 'Báo giá 2 cấp',
    groupLabel: '5. Nghiệp vụ phân phối & Kế toán kho',
    listPath: '/pppt/pricing-requests?tab=quote',
    listLabel: 'Quản trị giá bán',
    detailUrl: (id) => `/api/v1/pppt/price-quote-requests/${encodeURIComponent(id)}`,
    createUrl: '/api/v1/pppt/price-quote-requests',
    tab2Label: '2. Phê duyệt 2 cấp (Maker ≠ L1 ≠ L2)',
    tab3Label: '3. Nhật ký chứng từ & Biên lợi nhuận',
  },
  'stock-out': {
    ns: 'pppt',
    title: 'Phiếu yêu cầu xuất kho phụ tùng',
    shortLabel: 'Lệnh xuất kho',
    groupLabel: '5. Nghiệp vụ phân phối & Kế toán kho',
    listPath: '/pppt/warehouse-shipping?tab=stockout',
    listLabel: 'Kho & Vận chuyển',
    detailUrl: (id) => `/api/v1/pppt/stock-out-orders/${encodeURIComponent(id)}`,
    createUrl: '/api/v1/pppt/stock-out-orders',
    pdfSlipUrl: (id) => `/api/v1/export/stock-out-orders/${encodeURIComponent(id)}/slip.pdf`,
    tab2Label: '2. Phê duyệt & Thẻ kho xuất (Bin/Lot)',
    tab3Label: '3. Bút toán Sổ cái (GL) & Nhật ký',
  },
  'shipping-notes': {
    ns: 'pppt',
    title: 'Phiếu vận chuyển & Xác nhận giao hàng (POD)',
    shortLabel: 'Phiếu giao hàng',
    groupLabel: '5. Nghiệp vụ phân phối & Kế toán kho',
    listPath: '/pppt/warehouse-shipping?tab=shipping',
    listLabel: 'Kho & Vận chuyển',
    detailUrl: (id) => `/api/v1/pppt/shipping-notes/${encodeURIComponent(id)}`,
    createUrl: '/api/v1/pppt/shipping-notes',
    pdfSlipUrl: (id) => `/api/v1/export/shipping-notes/${encodeURIComponent(id)}/slip.pdf`,
    tab2Label: '2. Chặng vận chuyển, POD & OS&D',
    tab3Label: '3. Nhật ký giao nhận & Chứng từ gốc',
  },
  'purchase-invoices': {
    ns: 'pppt',
    title: 'Hóa đơn mua hàng & Đối chiếu 3 chiều (PO–GRN–Inv)',
    shortLabel: 'Hóa đơn mua 3 chiều',
    groupLabel: '5. Nghiệp vụ phân phối & Kế toán kho',
    listPath: '/pppt/purchase-invoices',
    listLabel: 'Hóa đơn mua hàng',
    detailUrl: (id) => `/api/v1/pppt/purchase-invoices/${encodeURIComponent(id)}`,
    createUrl: '/api/v1/pppt/purchase-invoices',
    tab2Label: '2. Đối chiếu 3 chiều (PO ↔ GRN ↔ Inv)',
    tab3Label: '3. Bút toán Công nợ AP 331 & Nhật ký',
  },
  quotations: {
    ns: 'pppt',
    title: 'Báo giá bán sỉ phụ tùng đại lý',
    shortLabel: 'Báo giá bán',
    groupLabel: '5. Nghiệp vụ phân phối & Kế toán kho',
    listPath: '/pppt/quotations-ar?tab=quotes',
    listLabel: 'Báo giá & Công nợ AR',
    detailUrl: (id) => `/api/v1/pppt/quotations/${encodeURIComponent(id)}`,
    createUrl: '/api/v1/pppt/quotations',
    tab2Label: '2. Chính sách giá, Chiết khấu & Chuyển đơn',
    tab3Label: '3. Nhật ký chứng từ & Hiệu lực',
  },
  'sales-invoices': {
    ns: 'pppt',
    title: 'Hóa đơn bán hàng & Thu công nợ phải thu (AR)',
    shortLabel: 'Hóa đơn bán & AR',
    groupLabel: '5. Nghiệp vụ phân phối & Kế toán kho',
    listPath: '/pppt/quotations-ar?tab=ar',
    listLabel: 'Báo giá & Công nợ AR',
    detailUrl: (id) => `/api/v1/pppt/sales-invoices/${encodeURIComponent(id)}`,
    createUrl: '/api/v1/pppt/dealer-receipts',
    tab2Label: '2. Tiến độ thanh toán AR, Phiếu thu & Credit Note',
    tab3Label: '3. Chứng từ XML TT78 & Sổ cái 131',
  },
  'import-logistics': {
    ns: 'p2',
    title: 'Lô nhập khẩu (ASN) & Phân bổ Landed Cost',
    shortLabel: 'Nhập khẩu & Landed Cost',
    groupLabel: '6. Nhập khẩu, Kho thông minh & Chất lượng',
    listPath: '/p2/import-logistics',
    listLabel: 'Nhập khẩu & Chi phí',
    detailUrl: (id) => `/api/p2/import-shipments/detail/${encodeURIComponent(id)}`,
    createUrl: '/api/p2/import-shipments',
    tab2Label: '2. Tiến độ thông quan & Phân bổ Landed Cost',
    tab3Label: '3. Packing List JSON & Bút toán TK 1562',
  },
  recalls: {
    ns: 'p2',
    title: 'Chiến dịch Thu hồi phụ tùng lỗi & Kho cách ly',
    shortLabel: 'Thu hồi & Cách ly',
    groupLabel: '6. Nhập khẩu, Kho thông minh & Chất lượng',
    listPath: '/p2/quality-recall?tab=recalls',
    listLabel: 'Chất lượng & Thu hồi',
    detailUrl: (id) => `/api/p2/recalls/${encodeURIComponent(id)}`,
    createUrl: '/api/p2/recalls',
    tab2Label: '2. Tồn kho theo Lô/Kệ ảnh hưởng & Cách ly',
    tab3Label: '3. Thẻ kho cách ly & Nhật ký thu hồi',
  },
  'e-invoices': {
    ns: 'p2',
    title: 'Hóa đơn điện tử chuẩn Thông tư 78 (2.1.0)',
    shortLabel: 'HĐĐT TT78',
    groupLabel: '6. Nhập khẩu, Kho thông minh & Chất lượng',
    listPath: '/p2/quality-recall?tab=einvoices',
    listLabel: 'Hóa đơn điện tử TT78',
    detailUrl: (id) => `/api/p2/einvoices/${encodeURIComponent(id)}`,
    createUrl: '/api/p2/einvoices',
    pdfSlipUrl: (id) => `/api/v1/export/einvoices/${encodeURIComponent(id)}/slip.pdf`,
    tab2Label: '2. Chữ ký số XAdES & Kiểm định 8 tiêu chí TT78',
    tab3Label: '3. Trình xem XML TT78 & Nhật ký phát hành',
  },
};

function safeList(res) {
  if (!res) return [];
  if (Array.isArray(res)) return res;
  return res.items || res.data || [];
}

function Stepper({ steps }) {
  return (
    <div style={{ display: 'flex', flexWrap: 'wrap', gap: 10, marginBottom: 16 }}>
      {steps.map((s, i) => {
        const bg = s.state === 'done' ? '#ecfdf5' : s.state === 'active' ? '#f0f9ff' : s.state === 'error' ? '#fef2f2' : '#f8fafc';
        const bd = s.state === 'done' ? '#a7f3d0' : s.state === 'active' ? '#bae6fd' : s.state === 'error' ? '#fecaca' : '#e2e8f0';
        const clr = s.state === 'done' ? '#047857' : s.state === 'active' ? '#0284c7' : s.state === 'error' ? '#dc2626' : '#64748b';
        return (
          <div key={i} style={{ flex: '1 1 170px', background: bg, border: `1px solid ${bd}`, borderRadius: 10, padding: '10px 12px' }}>
            <div style={{ fontSize: 11, fontWeight: 700, textTransform: 'uppercase', color: clr }}>
              Bước {i + 1} · {s.state === 'done' ? 'Hoàn tất' : s.state === 'active' ? 'Đang xử lý' : s.state === 'error' ? 'Cảnh báo' : 'Chờ'}
            </div>
            <div style={{ fontSize: 13.5, fontWeight: 700, color: '#0f172a', marginTop: 2 }}>{s.title}</div>
            {s.meta && <div className="muted" style={{ marginTop: 3 }}>{s.meta}</div>}
          </div>
        );
      })}
    </div>
  );
}

function KvGrid({ items }) {
  return (
    <div className="dl">
      {items.map((it, idx) => (
        <div key={idx} className="dl-item">
          <span className="k">{it.k}</span>
          <span className="v">{it.v ?? '—'}</span>
        </div>
      ))}
    </div>
  );
}

// =========================================================================
// MAIN DEDICATED FULL-PAGE ERP DOCUMENT WORKSPACE
// =========================================================================
export function PpptDocumentDetailPage({ namespace, mode, setSubbarActions, setPageExport, flash }) {
  const { docType, id } = useParams();
  const navigate = useNavigate();
  const cfg = DOC_CONFIG[docType];
  const isCreate = mode === 'new' || id === 'new';

  const [tab, setTab] = useState('info');
  const [loading, setLoading] = useState(!isCreate);
  const [busy, setBusy] = useState(false);
  const [data, setData] = useState(null);
  const [errMsg, setErrMsg] = useState('');

  // Lookups for Create mode & inline forms
  const [parts, setParts] = useState([]);
  const [dealers, setDealers] = useState([]);
  const [suppliers, setSuppliers] = useState([]);
  const [warehouses, setWarehouses] = useState([]);
  const [pos, setPos] = useState([]);
  const [grns, setGrns] = useState([]);
  const [priceLists, setPriceLists] = useState([]);

  // Inline detail workflow inputs
  const [podSigner, setPodSigner] = useState('Đại diện nhận hàng');
  const [payAmount, setPayAmount] = useState('');
  const [payMethod, setPayMethod] = useState('BankTransfer');
  const [payRef, setPayRef] = useState('');
  const [extraCostType, setExtraCostType] = useState('Cước vận tải quốc tế');
  const [extraCostAmt, setExtraCostAmt] = useState(2500000);
  const [extraCostNote, setExtraCostNote] = useState('Chi phí bổ sung tại cảng');
  const [tt78Preview, setTt78Preview] = useState(null);

  // Create form header + multi-row SKU builder
  const [header, setHeader] = useState({});
  const [rows, setRows] = useState([]);

  const partMap = useMemo(() => {
    const m = {};
    for (const p of parts) {
      if (p.sku) m[p.sku.toUpperCase()] = p;
    }
    return m;
  }, [parts]);

  // Load master lookups for create mode (or when needed)
  useEffect(() => {
    let alive = true;
    if (!isCreate) return undefined;
    Promise.all([
      api.get('/api/parts?page=1&pageSize=200').catch(() => []),
      api.get('/api/v1/master/dealers').catch(() => []),
      api.get('/api/v1/master/suppliers').catch(() => []),
      api.get('/api/v1/master/warehouses').catch(() => []),
      api.get('/api/v1/purchase-orders').catch(() => []),
      api.get('/api/v1/grn').catch(() => []),
      api.get('/api/v1/master/price-lists').catch(() => []),
    ]).then(([p, d, s, w, poList, grnList, pl]) => {
      if (!alive) return;
      const pList = safeList(p);
      setParts(pList);
      setDealers(safeList(d));
      setSuppliers(safeList(s));
      setWarehouses(safeList(w));
      setPos(safeList(poList));
      setGrns(safeList(grnList));
      setPriceLists(safeList(pl));

      const firstPart = pList[0] || { sku: 'PT-OIL-5W30', name: 'Dầu động cơ tổng hợp 5W30 4L', unit: 'Chai', price: 450000, costPrice: 340000, vatRate: 10, locationBin: 'A1-01' };
      const secondPart = pList[1] || { sku: 'PT-FILTER-OIL', name: 'Lọc dầu động cơ chính hãng', unit: 'Cái', price: 125000, costPrice: 85000, vatRate: 8, locationBin: 'A1-05' };
      const postedGrn = safeList(grnList).find((g) => g.status === 'Posted' || g.status === 'Matched3Way');

      setHeader({
        priceListCode: safeList(pl)[0]?.code || 'PL-DEALER-TIER1',
        channelCode: 'DEALER_B2B',
        effectiveDate: new Date().toISOString().slice(0, 10),
        reason: 'Cập nhật bảng giá phụ tùng định kỳ',
        dealerCode: safeList(d)[0]?.dealerCode || 'VN001',
        purpose: 'Báo giá lô bảo dưỡng định kỳ cho đại lý 3S',
        orderTypeCode: 'XK-BAN',
        warehouseCode: safeList(w)[0]?.code || 'KHO-PT01',
        refDocNo: 'PO26030101',
        receiverName: safeList(d)[0]?.name || 'Đại lý 3S Hà Nội Auto Center',
        note: '',
        refType: 'B2B_ORDER',
        shipMethodCode: 'GHN',
        destinationAddress: '128 Phạm Văn Đồng, Bắc Từ Liêm, Hà Nội',
        driverName: 'Nguyễn Văn Tùng',
        vehiclePlate: '29C-884.12',
        freightFee: 120000,
        codAmount: 0,
        packageCount: 2,
        totalWeightKg: 18.5,
        supplierInvoiceNo: `HD-${Date.now().toString().slice(-6)}`,
        supplierInvoiceSerial: '1C26TAA',
        poNo: postedGrn?.poNo || safeList(poList)[0]?.poNo || 'PO-NCC-260303',
        grnNo: postedGrn?.grnNo || safeList(grnList)[0]?.grnNo || 'GRN-260301',
        invoiceDate: new Date().toISOString().slice(0, 10),
        dueDate: new Date(Date.now() + 30 * 86400000).toISOString().slice(0, 10),
        orderType: 'VOR',
        validDays: 15,
        // Sales invoice receipt
        invoiceNo: '',
        amount: 2500000,
        paymentMethod: 'BankTransfer',
        bankRef: `VCB-${Date.now().toString().slice(-6)}`,
        // Import logistics
        supplierCode: safeList(s)[0]?.code || 'NCC-MOBIS',
        containerNo: 'MSCU-8899123',
        billOfLadingNo: `BL-${Date.now().toString().slice(-6)}`,
        vesselOrFlight: 'MV HYUNDAI BUSAN',
        portOfDischarge: 'Cảng Hải Phòng',
        etaDate: new Date(Date.now() + 14 * 86400000).toISOString().slice(0, 10),
        freightCost: 12500000,
        insuranceCost: 1800000,
        customsDuty: 6400000,
        portHandlingCost: 2200000,
        // Recalls
        partSku: 'PT-BRAKE-PAD',
        affectedLotPattern: 'LOT-MB26*',
        severity: 'Cao',
        title: 'Chiến dịch kiểm tra và thu hồi má phanh lỗi theo lô',
        // E-Invoices
        buyerName: safeList(d)[0]?.name || 'Đại lý 3S Hà Nội Auto Center',
        buyerTaxCode: safeList(d)[0]?.taxCode || '0101234501',
        buyerAddress: safeList(d)[0]?.address || 'Phạm Văn Đồng, Hà Nội',
        formNo: '1',
        invoiceSeries: 'C26TPT',
        autoSign: true,
      });

      setRows([
        {
          partSku: firstPart.sku,
          partName: firstPart.name,
          unit: firstPart.unit || 'Cái',
          qty: 5,
          unitPrice: docType === 'purchase-invoices' || docType === 'import-logistics' ? (firstPart.costPrice || 340000) : (firstPart.price || 450000),
          vatRate: firstPart.vatRate ?? 8,
          binCode: firstPart.locationBin || 'A1-01',
          weightKg: 4.5,
          boxOrPalletNo: 'PAL-01',
        },
        {
          partSku: secondPart.sku,
          partName: secondPart.name,
          unit: secondPart.unit || 'Cái',
          qty: 10,
          unitPrice: docType === 'purchase-invoices' || docType === 'import-logistics' ? (secondPart.costPrice || 85000) : (secondPart.price || 125000),
          vatRate: secondPart.vatRate ?? 8,
          binCode: secondPart.locationBin || 'A1-05',
          weightKg: 3.0,
          boxOrPalletNo: 'PAL-02',
        },
      ]);
    });
    return () => { alive = false; };
  }, [isCreate, docType]);

  // Load detail document
  const loadDetail = useCallback(async () => {
    if (!cfg || isCreate || !id) return;
    setLoading(true);
    setErrMsg('');
    try {
      const res = await api.get(cfg.detailUrl(id));
      setData(res);
      if (docType === 'sales-invoices' && res?.invoice) {
        setPayAmount(String(res.invoice.remaining || 0));
        if (res.invoice.orderNo) {
          api.get(`/api/v1/invoices/tt78/b2b/${encodeURIComponent(res.invoice.orderNo)}/xml`)
            .then(setTt78Preview)
            .catch(() => setTt78Preview(null));
        }
      }
    } catch (e) {
      setErrMsg(e.message || 'Không tải được dữ liệu chứng từ.');
      flash?.(false, e.message);
    } finally {
      setLoading(false);
    }
  }, [cfg, isCreate, id, docType, flash]);

  useEffect(() => {
    setTab('info');
    setData(null);
    setTt78Preview(null);
    if (!isCreate) loadDetail();
  }, [isCreate, docType, id, loadDetail]);

  // Helper to resolve main document header object & code & status
  const docMeta = useMemo(() => {
    if (!data) return { code: id || 'Mới', status: 'Draft', obj: {} };
    switch (docType) {
      case 'price-changes':
        return { code: data.request?.requestNo, status: data.request?.status, obj: data.request || {} };
      case 'price-quotes':
        return { code: data.request?.requestNo, status: data.request?.status, obj: data.request || {} };
      case 'stock-out':
        return { code: data.orderNo, status: data.status, obj: data };
      case 'shipping-notes':
        return { code: data.note?.noteNo, status: data.note?.status, obj: data.note || {} };
      case 'purchase-invoices':
        return { code: data.doc?.docNo, status: data.doc?.status, obj: data.doc || {} };
      case 'quotations':
        return { code: data.quotation?.quoteNo, status: data.quotation?.status, obj: data.quotation || {} };
      case 'sales-invoices':
        return { code: data.invoice?.invoiceNo, status: data.invoice?.status, obj: data.invoice || {} };
      case 'import-logistics':
        return { code: data.shipment?.shipmentCode, status: data.shipment?.status, obj: data.shipment || {} };
      case 'recalls':
        return { code: data.campaign?.recallCode, status: data.campaign?.status, obj: data.campaign || {} };
      case 'e-invoices':
        return { code: data.invoice?.invoiceNo, status: data.invoice?.status, obj: data.invoice || {} };
      default:
        return { code: id, status: 'Draft', obj: data };
    }
  }, [data, docType, id]);

  // Build normalized table export for current document
  const buildDocExport = useCallback(() => {
    const lines = data?.lines || [];
    const code = docMeta.code || id || 'chung-tu';
    const title = `${cfg?.shortLabel || 'Chứng từ'} - ${code}`;
    if (docType === 'purchase-invoices') {
      return {
        title,
        cols: ['Mã SKU', 'Tên phụ tùng', 'SL PO', 'SL GRN đạt', 'SL HĐ', 'Đơn giá PO', 'Đơn giá HĐ', 'Thuế %', 'Thành tiền', 'Đối khớp'],
        rows: lines.map((l) => [l.partSku, l.partName, l.poQty, l.grnAcceptedQty, l.invoiceQty, l.poUnitCost, l.invoiceUnitCost, `${l.vatRate}%`, l.lineTotal, l.isMatched ? 'Khớp' : 'Lệch']),
      };
    }
    if (docType === 'price-changes') {
      return {
        title,
        cols: ['Mã SKU', 'Tên phụ tùng', 'Giá cũ', 'Giá mới trước VAT', 'VAT %', 'Giá mới sau VAT', '% Thay đổi'],
        rows: lines.map((l) => [l.partSku, l.partName, l.oldPrice, l.newPriceBeforeVat, `${l.vatRate}%`, l.newPriceAfterVat, `${l.changePct}%`]),
      };
    }
    if (docType === 'price-quotes') {
      return {
        title,
        cols: ['Mã SKU', 'Tên phụ tùng', 'SL', 'Giá vốn', 'Giá đề xuất', 'Giá duyệt', 'Biên LN %'],
        rows: lines.map((l) => [l.partSku, l.partName, l.qty, l.costPrice, l.proposedPrice, l.approvedPrice, `${l.marginPct}%`]),
      };
    }
    if (docType === 'import-logistics') {
      return {
        title,
        cols: ['Mã SKU', 'Tên phụ tùng', 'SL dự kiến', 'SL thực nhận', 'Đơn giá FOB', 'Giá vốn sau phân bổ', 'Kiện/Pallet'],
        rows: lines.map((l) => [l.partCode, l.partName, l.expectedQty, l.receivedQty, l.unitFobPrice, l.allocatedLandedUnitCost, l.boxOrPalletNo || '—']),
      };
    }
    if (docType === 'recalls') {
      const bins = data?.affectedBins || [];
      return {
        title,
        cols: ['Kho', 'Kệ Bin', 'Số lô', 'Tình trạng', 'Tồn kho', 'Giữ chỗ'],
        rows: bins.map((b) => [b.warehouseCode, b.binCode, b.lotNo, b.stockCondition, b.qtyOnHand, b.qtyReserved]),
      };
    }
    return {
      title,
      cols: ['Mã SKU', 'Tên phụ tùng', 'SL', 'Đơn giá', 'Thành tiền'],
      rows: lines.map((l) => [
        l.partSku || l.sku || l.partCode || '—',
        l.partName || l.name || '—',
        l.qty ?? l.requestedQty ?? l.expectedQty ?? 1,
        l.unitPrice ?? l.netPrice ?? l.unitCost ?? 0,
        l.lineTotal ?? 0,
      ]),
    };
  }, [cfg, data, docMeta.code, docType, id]);

  const handlePrintPdf = useCallback(() => {
    const key = docMeta.code || id;
    if (cfg?.pdfSlipUrl && key) {
      const url = cfg.pdfSlipUrl(key);
      openVinaPdfPreview(url, `${cfg.shortLabel} · ${key}`, `${docType}-${key}.pdf`, { revokeOnClose: false });
      flash?.(true, `Đang mở bản xem trước PDF A4 cho ${key}...`);
      return;
    }
    const exp = buildDocExport();
    downloadTableExport('pdf', exp.title, exp.cols, exp.rows);
  }, [cfg, docMeta.code, id, docType, buildDocExport, flash]);

  const handleExportExcel = useCallback(() => {
    const exp = buildDocExport();
    return downloadTableExport('xlsx', exp.title, exp.cols, exp.rows);
  }, [buildDocExport]);

  // Register top subbar export buttons
  useEffect(() => {
    if (isCreate || !data) {
      setPageExport?.(null);
      setSubbarActions?.(null);
      return;
    }
    setPageExport?.({
      title: `${cfg?.shortLabel || 'Chứng từ'} · ${docMeta.code}`,
      onExportExcel: handleExportExcel,
      onExportPdf: handlePrintPdf,
    });
    setSubbarActions?.(null);
  }, [isCreate, data, cfg, docMeta.code, handleExportExcel, handlePrintPdf, setPageExport, setSubbarActions]);

  // Multi-row SKU builder helpers
  const updateRow = (index, patch) => {
    setRows((prev) => prev.map((r, i) => {
      if (i !== index) return r;
      const next = { ...r, ...patch };
      if (patch.partSku !== undefined) {
        const p = partMap[String(patch.partSku).trim().toUpperCase()];
        if (p) {
          next.partName = p.name;
          next.unit = p.unit || 'Cái';
          next.vatRate = p.vatRate ?? 8;
          next.binCode = p.locationBin || 'A1-01';
          next.unitPrice = (docType === 'purchase-invoices' || docType === 'import-logistics' || docType === 'stock-out')
            ? (p.costPrice || p.price || 0)
            : (p.price || 0);
        }
      }
      return next;
    }));
  };

  const addRow = () => {
    const candidate = parts[rows.length % Math.max(1, parts.length)] || parts[0];
    setRows((prev) => [
      ...prev,
      {
        partSku: candidate?.sku || 'PT-OIL-5W30',
        partName: candidate?.name || '',
        unit: candidate?.unit || 'Cái',
        qty: 1,
        unitPrice: (docType === 'purchase-invoices' || docType === 'import-logistics' || docType === 'stock-out')
          ? (candidate?.costPrice || 100000)
          : (candidate?.price || 200000),
        vatRate: candidate?.vatRate ?? 8,
        binCode: candidate?.locationBin || 'A1-01',
        weightKg: 1.5,
        boxOrPalletNo: `PAL-0${prev.length + 1}`,
      },
    ]);
  };

  const removeRow = (index) => {
    setRows((prev) => (prev.length <= 1 ? prev : prev.filter((_, i) => i !== index)));
  };

  const builderTotals = useMemo(() => {
    let qty = 0;
    let sub = 0;
    let vat = 0;
    for (const r of rows) {
      const q = Number(r.qty || 0);
      const p = Number(r.unitPrice || 0);
      const vr = Number(r.vatRate || 0);
      const lineSub = docType === 'price-changes' ? p : q * p;
      const lineVat = Math.round((lineSub * vr) / 100);
      qty += q;
      sub += lineSub;
      vat += lineVat;
    }
    return { qty, sub, vat, grand: sub + vat };
  }, [rows, docType]);

  // Submit full-page Create form
  async function handleCreateSubmit(e) {
    e.preventDefault();
    if (!cfg) return;
    setBusy(true);
    try {
      let res = null;
      let targetKey = null;
      if (docType === 'price-changes') {
        res = await api.post(cfg.createUrl, {
          priceListCode: header.priceListCode,
          channelCode: header.channelCode,
          effectiveDate: header.effectiveDate,
          reason: header.reason,
          lines: rows.map((r) => ({ partSku: r.partSku, newPriceBeforeVat: Number(r.unitPrice), vatRate: Number(r.vatRate || 8) })),
        });
        targetKey = res.requestNo || res.id;
      } else if (docType === 'price-quotes') {
        res = await api.post(cfg.createUrl, {
          dealerCode: header.dealerCode,
          channelCode: header.channelCode,
          purpose: header.purpose,
          lines: rows.map((r) => ({ partSku: r.partSku, qty: Number(r.qty || 1), proposedPrice: Number(r.unitPrice) })),
        });
        targetKey = res.requestNo || res.id;
      } else if (docType === 'stock-out') {
        res = await api.post(cfg.createUrl, {
          orderTypeCode: header.orderTypeCode,
          warehouseCode: header.warehouseCode,
          refDocNo: header.refDocNo || null,
          receiverName: header.receiverName,
          note: header.note || null,
          lines: rows.map((r) => ({ partSku: r.partSku, requestedQty: Number(r.qty || 1), binCode: r.binCode || null })),
        });
        targetKey = res.orderNo || res.id;
      } else if (docType === 'shipping-notes') {
        res = await api.post(cfg.createUrl, {
          refType: header.refType,
          refDocNo: header.refDocNo,
          warehouseCode: header.warehouseCode,
          shipMethodCode: header.shipMethodCode,
          destinationAddress: header.destinationAddress,
          driverName: header.driverName,
          vehiclePlate: header.vehiclePlate,
          freightFee: Number(header.freightFee || 0),
          codAmount: Number(header.codAmount || 0),
          packageCount: Number(header.packageCount || 1),
          totalWeightKg: Number(header.totalWeightKg || 0),
          lines: rows.map((r) => ({ partSku: r.partSku, qty: Number(r.qty || 1), weightKg: Number(r.weightKg || 1) })),
        });
        targetKey = res.noteNo || res.id;
      } else if (docType === 'purchase-invoices') {
        res = await api.post(cfg.createUrl, {
          supplierInvoiceNo: header.supplierInvoiceNo,
          supplierInvoiceSerial: header.supplierInvoiceSerial,
          poNo: header.poNo,
          grnNo: header.grnNo,
          invoiceDate: header.invoiceDate,
          dueDate: header.dueDate,
          lines: rows.map((r) => ({
            partSku: r.partSku,
            invoiceQty: Number(r.qty || 1),
            invoiceUnitCost: Number(r.unitPrice || 0),
            vatRate: Number(r.vatRate || 8),
          })),
        });
        targetKey = res.doc?.docNo || res.docNo || res.id;
      } else if (docType === 'quotations') {
        res = await api.post(cfg.createUrl, {
          dealerCode: header.dealerCode,
          orderType: header.orderType,
          priceListCode: header.priceListCode,
          validDays: Number(header.validDays || 15),
          lines: rows.map((r) => ({ sku: r.partSku, qty: Number(r.qty || 1) })),
        });
        targetKey = res.q?.quoteNo || res.quoteNo || res.id;
      } else if (docType === 'sales-invoices') {
        await api.post('/api/v1/pppt/dealer-receipts', {
          dealerCode: header.dealerCode,
          invoiceNo: header.invoiceNo || null,
          amount: Number(header.amount || 0),
          paymentMethod: header.paymentMethod,
          bankRef: header.bankRef || null,
        });
        flash?.(true, 'Đã ghi nhận phiếu thu công nợ phải thu đại lý (Nợ 112 / Có 131).');
        navigate(header.invoiceNo ? `/pppt/sales-invoices/${encodeURIComponent(header.invoiceNo)}` : cfg.listPath);
        return;
      } else if (docType === 'import-logistics') {
        res = await api.post(cfg.createUrl, {
          poNo: header.poNo || null,
          supplierCode: header.supplierCode,
          billOfLadingNo: header.billOfLadingNo,
          containerNo: header.containerNo,
          vesselOrFlight: header.vesselOrFlight,
          portOfDischarge: header.portOfDischarge,
          etaDate: header.etaDate,
          freightCost: Number(header.freightCost || 0),
          insuranceCost: Number(header.insuranceCost || 0),
          customsDuty: Number(header.customsDuty || 0),
          portHandlingCost: Number(header.portHandlingCost || 0),
          notes: header.note || `${header.vesselOrFlight} -> ${header.portOfDischarge}`,
          lines: rows.map((r) => ({
            partSku: r.partSku,
            expectedQty: Number(r.qty || 1),
            unitFobPrice: Number(r.unitPrice || 0),
            boxOrPalletNo: r.boxOrPalletNo || 'PAL-01',
          })),
        });
        targetKey = res.shipment?.shipmentCode || res.shipment?.id || res.id;
      } else if (docType === 'recalls') {
        res = await api.post(cfg.createUrl, {
          title: header.title,
          partSku: header.partSku,
          affectedLotPattern: header.affectedLotPattern,
          severity: header.severity,
          notes: header.note || header.title,
        });
        targetKey = res.recallCode || res.id;
      } else if (docType === 'e-invoices') {
        res = await api.post(cfg.createUrl, {
          buyerName: header.buyerName,
          buyerTaxCode: header.buyerTaxCode,
          buyerAddress: header.buyerAddress,
          formNo: header.formNo,
          invoiceSeries: header.invoiceSeries,
          autoSign: Boolean(header.autoSign),
          lines: rows.map((r) => ({
            partSku: r.partSku,
            partName: r.partName || partMap[r.partSku?.toUpperCase()]?.name || r.partSku,
            unit: r.unit || 'Cái',
            qty: Number(r.qty || 1),
            unitPrice: Number(r.unitPrice || 0),
            vatRate: Number(r.vatRate || 8),
          })),
        });
        targetKey = res.invoiceNo || res.id;
      }

      flash?.(true, `Đã tạo thành công chứng từ ${targetKey || ''}.`);
      if (targetKey) {
        navigate(`/${cfg.ns}/${docType}/${encodeURIComponent(targetKey)}`);
      } else {
        navigate(cfg.listPath);
      }
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  // Workflow action executor for detail mode
  async function runAction(url, body, okMsg) {
    setBusy(true);
    try {
      await api.post(url, body ?? {});
      flash?.(true, okMsg);
      await loadDetail();
    } catch (err) {
      flash?.(false, err.message);
    } finally {
      setBusy(false);
    }
  }

  if (!cfg) {
    return (
      <div className="card">
        <h3>Không tìm thấy loại chứng từ "{docType}"</h3>
        <Link to="/" className="btn ghost sm">← Quay lại bảng điều hành</Link>
      </div>
    );
  }

  // =========================================================================
  // RENDER: FULL-PAGE CREATE WORKSPACE (/:docType/new)
  // =========================================================================
  if (isCreate) {
    const usesLineBuilder = docType !== 'recalls' && docType !== 'sales-invoices';
    return (
      <div data-no-row-detail="true" style={{ paddingBottom: 72 }}>
        <div className="card" style={{ marginBottom: 14 }}>
          <div className="row" style={{ justifyContent: 'space-between', alignItems: 'flex-start', gap: 12 }}>
            <div>
              <div className="muted" style={{ marginBottom: 6 }}>
                <Link to={cfg.listPath} style={{ color: 'var(--brand)', textDecoration: 'none', fontWeight: 600 }}>{cfg.listLabel}</Link>
                {' / '}
                <span>Lập chứng từ mới</span>
              </div>
              <h2 style={{ margin: 0, fontSize: 20, fontWeight: 800 }}>+ Lập mới · {cfg.title}</h2>
              <p className="muted" style={{ margin: '4px 0 0' }}>
                Biểu mẫu toàn trang hỗ trợ chọn danh mục thật & nhập nhiều dòng phụ tùng (SKU), tự động tính tổng tiền và thuế GTGT.
              </p>
            </div>
            <button type="button" className="btn ghost" onClick={() => navigate(cfg.listPath)}>
              <ArrowLeft size={15} /> Quay lại danh sách
            </button>
          </div>
        </div>

        <form onSubmit={handleCreateSubmit}>
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>1. Thông tin chung chứng từ</h3>
            <div className="form-grid">
              {docType === 'price-changes' && (
                <>
                  <div>
                    <label>Mã bảng giá áp dụng</label>
                    <select value={header.priceListCode || ''} onChange={(e) => setHeader((h) => ({ ...h, priceListCode: e.target.value }))}>
                      {(priceLists.length > 0 ? priceLists : [{ code: 'PL-DEALER-TIER1', name: 'Bảng giá Đại lý Cấp 1' }]).map((pl) => (
                        <option key={pl.code} value={pl.code}>{pl.code} · {pl.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Kênh bán hàng</label>
                    <select value={header.channelCode || 'DEALER_B2B'} onChange={(e) => setHeader((h) => ({ ...h, channelCode: e.target.value }))}>
                      <option value="DEALER_B2B">DEALER_B2B · Đại lý 3S</option>
                      <option value="WORKSHOP_3S">WORKSHOP_3S · Xưởng Dịch vụ 3S</option>
                      <option value="WARRANTY_OEM">WARRANTY_OEM · Bảo hành Hãng</option>
                      <option value="FLEET">FLEET · Đội xe Doanh nghiệp</option>
                    </select>
                  </div>
                  <div>
                    <label>Ngày hiệu lực</label>
                    <input type="date" value={header.effectiveDate || ''} onChange={(e) => setHeader((h) => ({ ...h, effectiveDate: e.target.value }))} />
                  </div>
                  <div>
                    <label>Lý do điều chỉnh giá</label>
                    <input required value={header.reason || ''} onChange={(e) => setHeader((h) => ({ ...h, reason: e.target.value }))} />
                  </div>
                </>
              )}

              {docType === 'price-quotes' && (
                <>
                  <div>
                    <label>Đại lý đề nghị giá</label>
                    <select value={header.dealerCode || ''} onChange={(e) => setHeader((h) => ({ ...h, dealerCode: e.target.value }))}>
                      {(dealers.length > 0 ? dealers : [{ dealerCode: 'VN001', name: 'Đại lý 3S Hà Nội' }]).map((d) => (
                        <option key={d.dealerCode} value={d.dealerCode}>{d.dealerCode} · {d.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Kênh bán hàng</label>
                    <select value={header.channelCode || 'DEALER_B2B'} onChange={(e) => setHeader((h) => ({ ...h, channelCode: e.target.value }))}>
                      <option value="DEALER_B2B">DEALER_B2B · Đại lý 3S</option>
                      <option value="WORKSHOP_3S">WORKSHOP_3S · Xưởng Dịch vụ 3S</option>
                      <option value="FLEET">FLEET · Đội xe Doanh nghiệp</option>
                    </select>
                  </div>
                  <div style={{ gridColumn: 'span 2' }}>
                    <label>Mục đích / Ghi chú trình duyệt 2 cấp</label>
                    <input required value={header.purpose || ''} onChange={(e) => setHeader((h) => ({ ...h, purpose: e.target.value }))} />
                  </div>
                </>
              )}

              {docType === 'stock-out' && (
                <>
                  <div>
                    <label>Loại yêu cầu xuất kho</label>
                    <select value={header.orderTypeCode || 'XK-BAN'} onChange={(e) => setHeader((h) => ({ ...h, orderTypeCode: e.target.value }))}>
                      <option value="XK-BAN">XK-BAN · Xuất bán Đại lý B2B</option>
                      <option value="XK-XUONG">XK-XUONG · Xuất cấp Xưởng RO</option>
                      <option value="XK-BH">XK-BH · Xuất Bảo hành Hãng</option>
                      <option value="XK-NOIBO">XK-NOIBO · Xuất sử dụng Nội bộ</option>
                      <option value="XK-HUY">XK-HUY · Xuất hủy / Thanh lý</option>
                    </select>
                  </div>
                  <div>
                    <label>Kho xuất hàng</label>
                    <select value={header.warehouseCode || 'KHO-PT01'} onChange={(e) => setHeader((h) => ({ ...h, warehouseCode: e.target.value }))}>
                      {(warehouses.length > 0 ? warehouses : [{ code: 'KHO-PT01', name: 'Kho Trung tâm Hà Nội' }]).map((w) => (
                        <option key={w.code} value={w.code}>{w.code} · {w.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Người nhận / Đại lý</label>
                    <input required value={header.receiverName || ''} onChange={(e) => setHeader((h) => ({ ...h, receiverName: e.target.value }))} />
                  </div>
                  <div>
                    <label>Số chứng từ tham chiếu (Đơn B2B / RO)</label>
                    <input value={header.refDocNo || ''} onChange={(e) => setHeader((h) => ({ ...h, refDocNo: e.target.value }))} />
                  </div>
                  <div style={{ gridColumn: '1 / -1' }}>
                    <label>Ghi chú xuất kho</label>
                    <input value={header.note || ''} onChange={(e) => setHeader((h) => ({ ...h, note: e.target.value }))} placeholder="VD: Giao gấp cho xe nằm xưởng VOR..." />
                  </div>
                </>
              )}

              {docType === 'shipping-notes' && (
                <>
                  <div>
                    <label>Loại chứng từ gốc</label>
                    <select value={header.refType || 'B2B_ORDER'} onChange={(e) => setHeader((h) => ({ ...h, refType: e.target.value }))}>
                      <option value="B2B_ORDER">Đơn bán sỉ B2B</option>
                      <option value="STOCK_OUT">Phiếu xuất kho</option>
                      <option value="TRANSFER">Phiếu điều chuyển kho</option>
                    </select>
                  </div>
                  <div>
                    <label>Số chứng từ gốc</label>
                    <input required value={header.refDocNo || ''} onChange={(e) => setHeader((h) => ({ ...h, refDocNo: e.target.value }))} />
                  </div>
                  <div>
                    <label>Kho xuất phát</label>
                    <select value={header.warehouseCode || 'KHO-PT01'} onChange={(e) => setHeader((h) => ({ ...h, warehouseCode: e.target.value }))}>
                      {(warehouses.length > 0 ? warehouses : [{ code: 'KHO-PT01', name: 'Kho Trung tâm Hà Nội' }]).map((w) => (
                        <option key={w.code} value={w.code}>{w.code} · {w.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Đơn vị vận chuyển</label>
                    <input required value={header.shipMethodCode || 'GHN'} onChange={(e) => setHeader((h) => ({ ...h, shipMethodCode: e.target.value }))} />
                  </div>
                  <div>
                    <label>Tài xế</label>
                    <input value={header.driverName || ''} onChange={(e) => setHeader((h) => ({ ...h, driverName: e.target.value }))} />
                  </div>
                  <div>
                    <label>Biển số xe</label>
                    <input value={header.vehiclePlate || ''} onChange={(e) => setHeader((h) => ({ ...h, vehiclePlate: e.target.value }))} />
                  </div>
                  <div>
                    <label>Cước vận chuyển (VNĐ)</label>
                    <input type="number" min="0" value={header.freightFee ?? 0} onChange={(e) => setHeader((h) => ({ ...h, freightFee: e.target.value }))} />
                  </div>
                  <div>
                    <label>Thu hộ COD (VNĐ)</label>
                    <input type="number" min="0" value={header.codAmount ?? 0} onChange={(e) => setHeader((h) => ({ ...h, codAmount: e.target.value }))} />
                  </div>
                  <div style={{ gridColumn: '1 / -1' }}>
                    <label>Địa chỉ giao hàng chi tiết</label>
                    <input required value={header.destinationAddress || ''} onChange={(e) => setHeader((h) => ({ ...h, destinationAddress: e.target.value }))} />
                  </div>
                </>
              )}

              {docType === 'purchase-invoices' && (
                <>
                  <div>
                    <label>Số hóa đơn nhà cung cấp</label>
                    <input required value={header.supplierInvoiceNo || ''} onChange={(e) => setHeader((h) => ({ ...h, supplierInvoiceNo: e.target.value }))} />
                  </div>
                  <div>
                    <label>Ký hiệu hóa đơn NCC</label>
                    <input value={header.supplierInvoiceSerial || '1C26TAA'} onChange={(e) => setHeader((h) => ({ ...h, supplierInvoiceSerial: e.target.value }))} />
                  </div>
                  <div>
                    <label>Đơn mua hàng (PO)</label>
                    <select required value={header.poNo || ''} onChange={(e) => setHeader((h) => ({ ...h, poNo: e.target.value }))}>
                      <option value="">-- Chọn đơn mua hàng (PO) --</option>
                      {pos.map((po) => (
                        <option key={po.poNo} value={po.poNo}>{po.poNo}{po.supplierName ? ` · ${po.supplierName}` : ''}</option>
                      ))}
                      {header.poNo && !pos.some((po) => po.poNo === header.poNo) && (
                        <option value={header.poNo}>{header.poNo}</option>
                      )}
                    </select>
                  </div>
                  <div>
                    <label>Phiếu nhập kho đã ghi sổ (GRN)</label>
                    <select required value={header.grnNo || ''} onChange={(e) => setHeader((h) => ({ ...h, grnNo: e.target.value }))}>
                      <option value="">-- Chọn phiếu nhập kho (GRN) --</option>
                      {grns.map((g) => (
                        <option key={g.grnNo} value={g.grnNo}>{g.grnNo}{g.poNo ? ` · ${g.poNo}` : ''} · {viStatus(g.status)}</option>
                      ))}
                      {header.grnNo && !grns.some((g) => g.grnNo === header.grnNo) && (
                        <option value={header.grnNo}>{header.grnNo}</option>
                      )}
                    </select>
                  </div>
                  <div>
                    <label>Ngày hóa đơn</label>
                    <input type="date" value={header.invoiceDate || ''} onChange={(e) => setHeader((h) => ({ ...h, invoiceDate: e.target.value }))} />
                  </div>
                  <div>
                    <label>Hạn thanh toán AP</label>
                    <input type="date" value={header.dueDate || ''} onChange={(e) => setHeader((h) => ({ ...h, dueDate: e.target.value }))} />
                  </div>
                </>
              )}

              {docType === 'quotations' && (
                <>
                  <div>
                    <label>Đại lý nhận báo giá</label>
                    <select value={header.dealerCode || ''} onChange={(e) => setHeader((h) => ({ ...h, dealerCode: e.target.value }))}>
                      {(dealers.length > 0 ? dealers : [{ dealerCode: 'VN001', name: 'Đại lý 3S Hà Nội' }]).map((d) => (
                        <option key={d.dealerCode} value={d.dealerCode}>{d.dealerCode} · {d.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Loại đơn hàng</label>
                    <select value={header.orderType || 'VOR'} onChange={(e) => setHeader((h) => ({ ...h, orderType: e.target.value }))}>
                      <option value="Stock">Stock · Đặt định kỳ</option>
                      <option value="VOR">VOR · Khẩn cấp xe nằm xưởng</option>
                      <option value="Warranty">Warranty · Bảo hành chính hãng</option>
                      <option value="Campaign">Campaign · Chiến dịch kỹ thuật</option>
                    </select>
                  </div>
                  <div>
                    <label>Bảng giá áp dụng</label>
                    <select value={header.priceListCode || 'PL-DEALER-TIER1'} onChange={(e) => setHeader((h) => ({ ...h, priceListCode: e.target.value }))}>
                      {(priceLists.length > 0 ? priceLists : [{ code: 'PL-DEALER-TIER1', name: 'Bảng giá Đại lý Cấp 1' }]).map((pl) => (
                        <option key={pl.code} value={pl.code}>{pl.code} · {pl.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Số ngày hiệu lực báo giá</label>
                    <input type="number" min="1" value={header.validDays || 15} onChange={(e) => setHeader((h) => ({ ...h, validDays: e.target.value }))} />
                  </div>
                </>
              )}

              {docType === 'sales-invoices' && (
                <>
                  <div>
                    <label>Đại lý thanh toán công nợ AR</label>
                    <select value={header.dealerCode || ''} onChange={(e) => setHeader((h) => ({ ...h, dealerCode: e.target.value }))}>
                      {(dealers.length > 0 ? dealers : [{ dealerCode: 'VN001', name: 'Đại lý 3S Hà Nội' }]).map((d) => (
                        <option key={d.dealerCode} value={d.dealerCode}>{d.dealerCode} · {d.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Số hóa đơn chỉ định (để trống để tự cấn trừ FIFO)</label>
                    <input value={header.invoiceNo || ''} onChange={(e) => setHeader((h) => ({ ...h, invoiceNo: e.target.value }))} placeholder="VD: SINV-2603-001" />
                  </div>
                  <div>
                    <label>Số tiền thu (VNĐ)</label>
                    <input type="number" min="1" required value={header.amount || 0} onChange={(e) => setHeader((h) => ({ ...h, amount: e.target.value }))} />
                  </div>
                  <div>
                    <label>Hình thức thanh toán</label>
                    <select value={header.paymentMethod || 'BankTransfer'} onChange={(e) => setHeader((h) => ({ ...h, paymentMethod: e.target.value }))}>
                      <option value="BankTransfer">Chuyển khoản ngân hàng (TK 112)</option>
                      <option value="VietQR">Quét mã VietQR</option>
                      <option value="Cash">Tiền mặt tại quầy</option>
                    </select>
                  </div>
                  <div>
                    <label>Số tham chiếu ngân hàng / Ủy nhiệm chi</label>
                    <input value={header.bankRef || ''} onChange={(e) => setHeader((h) => ({ ...h, bankRef: e.target.value }))} />
                  </div>
                </>
              )}

              {docType === 'import-logistics' && (
                <>
                  <div>
                    <label>Nhà cung cấp nước ngoài</label>
                    <select value={header.supplierCode || ''} onChange={(e) => setHeader((h) => ({ ...h, supplierCode: e.target.value }))}>
                      {(suppliers.length > 0 ? suppliers : [{ code: 'NCC-MOBIS', name: 'Hyundai Mobis' }]).map((s) => (
                        <option key={s.code} value={s.code}>{s.code} · {s.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Đơn mua hàng liên kết (tùy chọn)</label>
                    <select value={header.poNo || ''} onChange={(e) => setHeader((h) => ({ ...h, poNo: e.target.value }))}>
                      <option value="">-- Không liên kết PO --</option>
                      {pos.map((po) => (
                        <option key={po.poNo} value={po.poNo}>{po.poNo}{po.supplierName ? ` · ${po.supplierName}` : ''}</option>
                      ))}
                      {header.poNo && !pos.some((po) => po.poNo === header.poNo) && (
                        <option value={header.poNo}>{header.poNo}</option>
                      )}
                    </select>
                  </div>
                  <div>
                    <label>Số vận đơn (Bill of Lading)</label>
                    <input required value={header.billOfLadingNo || ''} onChange={(e) => setHeader((h) => ({ ...h, billOfLadingNo: e.target.value }))} />
                  </div>
                  <div>
                    <label>Số Container</label>
                    <input required value={header.containerNo || ''} onChange={(e) => setHeader((h) => ({ ...h, containerNo: e.target.value }))} />
                  </div>
                  <div>
                    <label>Tên tàu / Chuyến bay</label>
                    <input value={header.vesselOrFlight || ''} onChange={(e) => setHeader((h) => ({ ...h, vesselOrFlight: e.target.value }))} />
                  </div>
                  <div>
                    <label>Ngày dự kiến cập cảng (ETA)</label>
                    <input type="date" value={header.etaDate || ''} onChange={(e) => setHeader((h) => ({ ...h, etaDate: e.target.value }))} />
                  </div>
                  <div>
                    <label>Cước vận tải quốc tế (VNĐ)</label>
                    <input type="number" min="0" value={header.freightCost ?? 0} onChange={(e) => setHeader((h) => ({ ...h, freightCost: e.target.value }))} />
                  </div>
                  <div>
                    <label>Bảo hiểm hàng hóa (VNĐ)</label>
                    <input type="number" min="0" value={header.insuranceCost ?? 0} onChange={(e) => setHeader((h) => ({ ...h, insuranceCost: e.target.value }))} />
                  </div>
                  <div>
                    <label>Thuế nhập khẩu (VNĐ)</label>
                    <input type="number" min="0" value={header.customsDuty ?? 0} onChange={(e) => setHeader((h) => ({ ...h, customsDuty: e.target.value }))} />
                  </div>
                  <div>
                    <label>Phí cảng & làm hàng (VNĐ)</label>
                    <input type="number" min="0" value={header.portHandlingCost ?? 0} onChange={(e) => setHeader((h) => ({ ...h, portHandlingCost: e.target.value }))} />
                  </div>
                </>
              )}

              {docType === 'recalls' && (
                <>
                  <div style={{ gridColumn: '1 / -1' }}>
                    <label>Tiêu đề chiến dịch thu hồi</label>
                    <input required value={header.title || ''} onChange={(e) => setHeader((h) => ({ ...h, title: e.target.value }))} />
                  </div>
                  <div>
                    <label>Phụ tùng bị ảnh hưởng</label>
                    <select value={header.partSku || 'PT-BRAKE-PAD'} onChange={(e) => setHeader((h) => ({ ...h, partSku: e.target.value }))}>
                      {(parts.length > 0 ? parts : [{ sku: 'PT-BRAKE-PAD', name: 'Bộ má phanh đĩa trước' }]).map((p) => (
                        <option key={p.sku} value={p.sku}>{p.sku} · {p.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label>Mẫu số lô thu hồi (hỗ trợ wildcard *)</label>
                    <input required value={header.affectedLotPattern || ''} onChange={(e) => setHeader((h) => ({ ...h, affectedLotPattern: e.target.value }))} placeholder="VD: LOT-MB26*" />
                  </div>
                  <div>
                    <label>Mức độ nghiêm trọng</label>
                    <select value={header.severity || 'Cao'} onChange={(e) => setHeader((h) => ({ ...h, severity: e.target.value }))}>
                      <option value="Cao">Cao (Khẩn cấp an toàn)</option>
                      <option value="Trung bình">Trung bình</option>
                      <option value="Thấp">Thấp</option>
                    </select>
                  </div>
                  <div style={{ gridColumn: '1 / -1' }}>
                    <label>Thông báo kỹ thuật / Hướng dẫn cách ly</label>
                    <textarea rows={3} value={header.note || ''} onChange={(e) => setHeader((h) => ({ ...h, note: e.target.value }))} placeholder="Nhập hướng dẫn kiểm định & cách ly tồn kho..." />
                  </div>
                </>
              )}

              {docType === 'e-invoices' && (
                <>
                  <div>
                    <label>Chọn nhanh đại lý bên mua</label>
                    <select
                      value=""
                      onChange={(e) => {
                        const d = dealers.find((x) => x.dealerCode === e.target.value);
                        if (d) setHeader((h) => ({ ...h, buyerName: d.name, buyerTaxCode: d.taxCode || '', buyerAddress: d.address || '' }));
                      }}
                    >
                      <option value="">-- Chọn đại lý để điền tự động --</option>
                      {dealers.map((d) => <option key={d.dealerCode} value={d.dealerCode}>{d.dealerCode} · {d.name}</option>)}
                    </select>
                  </div>
                  <div>
                    <label>Tên đơn vị mua hàng</label>
                    <input required value={header.buyerName || ''} onChange={(e) => setHeader((h) => ({ ...h, buyerName: e.target.value }))} />
                  </div>
                  <div>
                    <label>Mã số thuế bên mua</label>
                    <input required value={header.buyerTaxCode || ''} onChange={(e) => setHeader((h) => ({ ...h, buyerTaxCode: e.target.value }))} />
                  </div>
                  <div>
                    <label>Mẫu số / Ký hiệu TT78</label>
                    <div className="row" style={{ gap: 6 }}>
                      <input style={{ width: 64 }} value={header.formNo || '1'} onChange={(e) => setHeader((h) => ({ ...h, formNo: e.target.value }))} />
                      <input style={{ flex: 1 }} value={header.invoiceSeries || 'C26TPT'} onChange={(e) => setHeader((h) => ({ ...h, invoiceSeries: e.target.value }))} />
                    </div>
                  </div>
                  <div style={{ gridColumn: '1 / -1' }}>
                    <label>Địa chỉ bên mua</label>
                    <input value={header.buyerAddress || ''} onChange={(e) => setHeader((h) => ({ ...h, buyerAddress: e.target.value }))} />
                  </div>
                  <div>
                    <label style={{ display: 'inline-flex', alignItems: 'center', gap: 8, cursor: 'pointer', marginTop: 4 }}>
                      <input type="checkbox" checked={Boolean(header.autoSign)} onChange={(e) => setHeader((h) => ({ ...h, autoSign: e.target.checked }))} />
                      Tự động ký số XAdES-BES & cấp mã Cơ quan thuế
                    </label>
                  </div>
                </>
              )}
            </div>
          </div>

          {usesLineBuilder && (
            <div className="card">
              <div className="card-header">
                <div>
                  <h3 className="card-title">2. Danh sách dòng phụ tùng (Đa dòng SKU)</h3>
                  <div className="muted">Thêm hoặc bớt dòng phụ tùng linh hoạt, đơn giá & thuế tự động gợi ý theo danh mục phụ tùng.</div>
                </div>
                <button type="button" className="btn sm" onClick={addRow}>
                  <Plus size={15} /> Thêm dòng phụ tùng
                </button>
              </div>

              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th style={{ width: 42 }}>#</th>
                      <th style={{ minWidth: 230 }}>Phụ tùng (SKU)</th>
                      {docType !== 'price-changes' && <th style={{ width: 100 }}>Số lượng</th>}
                      {docType === 'stock-out' && <th style={{ width: 110 }}>Vị trí kệ</th>}
                      {docType === 'shipping-notes' && <th style={{ width: 110 }}>Khối lượng (kg)</th>}
                      {docType === 'import-logistics' && <th style={{ width: 120 }}>Kiện / Pallet</th>}
                      {docType !== 'stock-out' && docType !== 'shipping-notes' && docType !== 'quotations' && (
                        <th style={{ width: 150 }}>
                          {docType === 'price-changes' ? 'Giá mới trước VAT' : docType === 'price-quotes' ? 'Giá đề xuất' : docType === 'import-logistics' ? 'Đơn giá FOB' : 'Đơn giá (VNĐ)'}
                        </th>
                      )}
                      {(docType === 'price-changes' || docType === 'purchase-invoices' || docType === 'e-invoices') && (
                        <th style={{ width: 90 }}>VAT (%)</th>
                      )}
                      <th className="right" style={{ width: 150 }}>Thành tiền dự kiến</th>
                      <th style={{ width: 54 }}>Xóa</th>
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((r, idx) => {
                      const lineSub = docType === 'price-changes' ? Number(r.unitPrice || 0) : Number(r.qty || 0) * Number(r.unitPrice || 0);
                      const lineVat = (docType === 'price-changes' || docType === 'purchase-invoices' || docType === 'e-invoices')
                        ? Math.round((lineSub * Number(r.vatRate || 0)) / 100)
                        : 0;
                      return (
                        <tr key={idx}>
                          <td className="mono">{idx + 1}</td>
                          <td>
                            <select value={r.partSku} onChange={(e) => updateRow(idx, { partSku: e.target.value })}>
                              {parts.map((p) => (
                                <option key={p.sku} value={p.sku}>{p.sku} · {p.name} (Tồn: {p.stockQty})</option>
                              ))}
                              {!partMap[r.partSku?.toUpperCase()] && <option value={r.partSku}>{r.partSku}</option>}
                            </select>
                          </td>
                          {docType !== 'price-changes' && (
                            <td>
                              <input type="number" min="1" value={r.qty} onChange={(e) => updateRow(idx, { qty: e.target.value })} />
                            </td>
                          )}
                          {docType === 'stock-out' && (
                            <td>
                              <input value={r.binCode || ''} onChange={(e) => updateRow(idx, { binCode: e.target.value })} />
                            </td>
                          )}
                          {docType === 'shipping-notes' && (
                            <td>
                              <input type="number" step="0.1" min="0" value={r.weightKg ?? 1} onChange={(e) => updateRow(idx, { weightKg: e.target.value })} />
                            </td>
                          )}
                          {docType === 'import-logistics' && (
                            <td>
                              <input value={r.boxOrPalletNo || ''} onChange={(e) => updateRow(idx, { boxOrPalletNo: e.target.value })} />
                            </td>
                          )}
                          {docType !== 'stock-out' && docType !== 'shipping-notes' && docType !== 'quotations' && (
                            <td>
                              <input type="number" min="0" value={r.unitPrice} onChange={(e) => updateRow(idx, { unitPrice: e.target.value })} />
                            </td>
                          )}
                          {(docType === 'price-changes' || docType === 'purchase-invoices' || docType === 'e-invoices') && (
                            <td>
                              <select value={r.vatRate ?? 8} onChange={(e) => updateRow(idx, { vatRate: Number(e.target.value) })}>
                                <option value={0}>0%</option>
                                <option value={8}>8%</option>
                                <option value={10}>10%</option>
                              </select>
                            </td>
                          )}
                          <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(lineSub + lineVat)}</td>
                          <td>
                            <button type="button" className="btn xs ghost" disabled={rows.length <= 1} onClick={() => removeRow(idx)} title="Xóa dòng">
                              <Trash2 size={14} />
                            </button>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>

              <div className="row" style={{ justifyContent: 'flex-end', gap: 24, marginTop: 14, paddingTop: 12, borderTop: '1px solid var(--border)' }}>
                <div><span className="muted">Tổng số dòng:</span> <strong>{rows.length}</strong></div>
                {docType !== 'price-changes' && <div><span className="muted">Tổng SL:</span> <strong className="tnum">{fmtNum(builderTotals.qty)}</strong></div>}
                <div><span className="muted">Tạm tính:</span> <strong className="tnum">{fmtMoney(builderTotals.sub)}</strong></div>
                {(docType === 'price-changes' || docType === 'purchase-invoices' || docType === 'e-invoices') && (
                  <div><span className="muted">Thuế GTGT:</span> <strong className="tnum">{fmtMoney(builderTotals.vat)}</strong></div>
                )}
                <div style={{ fontSize: 15 }}><span className="muted">Tổng cộng:</span> <strong className="tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(builderTotals.grand)}</strong></div>
              </div>
            </div>
          )}

          <div className="row" style={{ justifyContent: 'flex-end', gap: 10 }}>
            <button type="button" className="btn ghost" onClick={() => navigate(cfg.listPath)}>Hủy bỏ</button>
            <button type="submit" className="btn" disabled={busy}>
              {busy ? 'Đang lưu chứng từ...' : `Lưu & Mở chi tiết ${cfg.shortLabel}`}
            </button>
          </div>
        </form>
      </div>
    );
  }

  // =========================================================================
  // RENDER: FULL-PAGE DETAIL WORKSPACE (/:docType/:id)
  // =========================================================================
  if (loading) {
    return (
      <div className="card" style={{ padding: 36, textAlign: 'center' }}>
        <div className="muted">Đang tải chi tiết chứng từ <strong>{id}</strong>...</div>
      </div>
    );
  }

  if (errMsg || !data) {
    return (
      <div className="card">
        <div className="flash err"><span>{errMsg || `Không tìm thấy chứng từ ${id}.`}</span></div>
        <button type="button" className="btn ghost" onClick={() => navigate(cfg.listPath)}>
          <ArrowLeft size={15} /> Quay lại danh sách
        </button>
      </div>
    );
  }

  const lines = data.lines || [];
  const journals = data.journals || [];
  const xmlText = data.invoice?.xmlPayload || tt78Preview?.xml || '';

  // KPI cards tailored per docType
  const kpis = (() => {
    switch (docType) {
      case 'price-changes':
        return [
          { label: 'Số dòng phụ tùng', val: fmtNum(lines.length), sub: `Bảng giá ${data.request?.priceListCode}` },
          { label: 'Thay đổi bình quân', val: `${data.summary?.avgChangePct ?? 0}%`, sub: `Kênh ${data.request?.channelCode}` },
          { label: 'Tổng giá mới (gồm VAT)', val: fmtMoney(data.summary?.totalNewAfterVat), sub: `Hiệu lực ${fmtDate(data.request?.effectiveDate)}` },
          { label: 'Trạng thái duyệt', val: viStatus(data.request?.status), sub: data.request?.approvedBy ? `Duyệt: ${data.request.approvedBy}` : 'Chờ phê duyệt Maker ≠ Checker' },
        ];
      case 'price-quotes':
        return [
          { label: 'Tổng giá trị đề xuất', val: fmtMoney(data.summary?.totalProposed), sub: `${lines.length} dòng · ${fmtNum(data.summary?.totalQty)} phụ tùng` },
          { label: 'Tổng giá trị phê duyệt', val: fmtMoney(data.summary?.totalApproved), sub: `Đại lý ${data.request?.dealerCode}` },
          { label: 'Biên lợi nhuận TB', val: `${data.summary?.avgMarginPct ?? 0}%`, sub: 'So với giá vốn bình quân' },
          { label: 'Trạng thái duyệt 2 cấp', val: viStatus(data.request?.status), sub: `L1: ${data.request?.level1ApprovedBy || 'Chờ'} · L2: ${data.request?.level2ApprovedBy || 'Chờ'}` },
        ];
      case 'stock-out':
        return [
          { label: 'Tổng giá vốn xuất kho', val: fmtMoney(data.totalCost), sub: `${lines.length} dòng phụ tùng` },
          { label: 'Loại xuất kho', val: data.orderTypeCode, sub: data.orderType?.name || 'Yêu cầu xuất kho' },
          { label: 'Kho xuất', val: data.warehouseCode, sub: `TK Nợ mặc định: ${data.orderType?.defaultDebitAccount || '632'}` },
          { label: 'Trạng thái phiếu', val: viStatus(data.status), sub: data.issuedBy ? `Đã xuất: ${data.issuedBy}` : (data.approvedBy ? `Đã duyệt: ${data.approvedBy}` : 'Chờ duyệt') },
        ];
      case 'shipping-notes':
        return [
          { label: 'Đơn vị vận chuyển', val: data.note?.carrierName || data.note?.shipMethodCode, sub: `Vận đơn: ${data.note?.trackingNo || '—'}` },
          { label: 'Cước vận chuyển', val: fmtMoney(data.note?.freightFee), sub: `COD: ${fmtMoney(data.note?.codAmount)}` },
          { label: 'Quy cách đóng gói', val: `${data.note?.packageCount || 1} kiện`, sub: `${Number(data.note?.totalWeightKg || 0).toFixed(1)} kg · ${lines.length} dòng` },
          { label: 'Xác nhận giao nhận (POD)', val: viStatus(data.note?.status), sub: data.note?.podSignedBy ? `Ký nhận: ${data.note.podSignedBy}` : 'Chưa ký POD' },
        ];
      case 'purchase-invoices':
        return [
          { label: 'Tổng thanh toán HĐ NCC', val: fmtMoney(data.doc?.grandTotal), sub: `Tiền hàng ${fmtMoney(data.doc?.subtotal)} + VAT ${fmtMoney(data.doc?.vatAmount)}` },
          { label: 'Kết quả đối chiếu 3 chiều', val: viStatus(data.doc?.matchStatus), sub: `${data.threeWaySummary?.matchedLineCount ?? 0}/${data.threeWaySummary?.totalLines ?? lines.length} dòng khớp ≤ 0,5%` },
          { label: 'Chênh lệch PO–GRN–Inv', val: fmtMoney(data.doc?.varianceAmount), sub: `PO ${data.doc?.poNo} ↔ GRN ${data.doc?.grnNo}` },
          { label: 'Hạch toán công nợ AP 331', val: viStatus(data.doc?.status), sub: data.doc?.postedAt ? `Ghi sổ: ${fmtDT(data.doc.postedAt)}` : 'Chưa ghi sổ AP 331' },
        ];
      case 'quotations':
        return [
          { label: 'Tổng sau chiết khấu', val: fmtMoney(data.quotation?.grandTotal), sub: `Chiết khấu: ${fmtMoney(data.quotation?.discountTotal)}` },
          { label: 'Bảng giá & Loại đơn', val: data.quotation?.priceListCode, sub: `Loại: ${viStatus(data.quotation?.orderType)}` },
          { label: 'Số dòng phụ tùng', val: fmtNum(lines.length), sub: `Hiệu lực đến ${fmtDate(data.quotation?.validUntil)}` },
          { label: 'Chuyển đơn bán sỉ', val: viStatus(data.quotation?.status), sub: data.quotation?.convertedOrderNo ? `Đơn: ${data.quotation.convertedOrderNo}` : 'Sẵn sàng chuyển đơn' },
        ];
      case 'sales-invoices':
        return [
          { label: 'Tổng giá trị hóa đơn', val: fmtMoney(data.invoice?.totalAmount), sub: `Đơn hàng ${data.invoice?.orderNo}` },
          { label: 'Đã thu + Giảm trừ CN', val: fmtMoney((data.invoice?.paidAmount || 0) + (data.invoice?.creditApplied || 0)), sub: `Thu: ${fmtMoney(data.invoice?.paidAmount)} · CN: ${fmtMoney(data.invoice?.creditApplied)}` },
          { label: 'Công nợ còn phải thu', val: fmtMoney(data.invoice?.remaining), sub: data.invoice?.overdueDays > 0 ? `Quá hạn ${data.invoice.overdueDays} ngày` : `Hạn TT: ${fmtDate(data.invoice?.dueDate)}` },
          { label: 'Trạng thái công nợ AR', val: viStatus(data.invoice?.status), sub: `Đại lý ${data.invoice?.dealerCode}` },
        ];
      case 'import-logistics':
        return [
          { label: 'Tổng giá trị FOB', val: fmtMoney(data.shipment?.totalFobValue), sub: `${lines.length} dòng hàng nhập khẩu` },
          { label: 'Tổng chi phí nhập khẩu', val: fmtMoney((data.shipment?.freightCost || 0) + (data.shipment?.insuranceCost || 0) + (data.shipment?.importDutyCost || 0) + (data.shipment?.portHandlingCost || 0)), sub: 'Cước + Bảo hiểm + Thuế + Cảng' },
          { label: 'Tổng giá vốn Landed Cost', val: fmtMoney(data.shipment?.totalLandedCost), sub: data.shipment?.landedCostAllocated ? 'Đã phân bổ vào giá vốn' : 'Chưa phân bổ vào giá vốn' },
          { label: 'Trạng thái lô nhập', val: viStatus(data.shipment?.status), sub: `ETA: ${fmtDate(data.shipment?.etaDate)}` },
        ];
      case 'recalls':
        return [
          { label: 'Phụ tùng & Mẫu lô', val: data.campaign?.partCode, sub: `Lô: ${data.campaign?.affectedLotPattern}` },
          { label: 'SL tồn kho ảnh hưởng', val: fmtNum(data.campaign?.affectedQty), sub: `${(data.affectedBins || []).length} vị trí kệ đang chứa` },
          { label: 'SL đã cách ly kho Q', val: fmtNum(data.campaign?.quarantinedQty), sub: `Mức độ: ${data.campaign?.severity}` },
          { label: 'Trạng thái chiến dịch', val: viStatus(data.campaign?.status), sub: `Ban hành: ${fmtDate(data.campaign?.issuedDate)}` },
        ];
      case 'e-invoices':
        return [
          { label: 'Tổng tiền thanh toán', val: fmtMoney(data.invoice?.totalAmount), sub: `Tiền hàng ${fmtMoney(data.invoice?.subtotal)} + VAT ${fmtMoney(data.invoice?.vatAmount)}` },
          { label: 'Mẫu số / Ký hiệu TT78', val: `${data.invoice?.formNo || '1'}${data.invoice?.invoiceSeries || ''}`, sub: `Số HĐ: ${data.invoice?.invoiceNo}` },
          { label: 'Kiểm định XML TT78', val: data.passedAll ? '8/8 Đạt chuẩn' : 'Cần rà soát', sub: data.invoice?.taxAuthorityCode || 'Chưa cấp mã CQT' },
          { label: 'Trạng thái HĐĐT', val: viStatus(data.invoice?.status), sub: `Phát hành: ${fmtDT(data.invoice?.issuedAt)}` },
        ];
      default:
        return [];
    }
  })();

  // Contextual Action Buttons per docType
  const actionButtons = (() => {
    const status = docMeta.status;
    const code = docMeta.code;
    if (docType === 'price-changes') {
      return (
        <>
          {status === 'Draft' && <button type="button" className="btn ghost sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/price-change-requests/${encodeURIComponent(code)}/submit`, {}, 'Đã gửi duyệt đề nghị đổi giá.')}>Gửi duyệt</button>}
          {(status === 'Draft' || status === 'Submitted') && (
            <>
              <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/price-change-requests/${encodeURIComponent(code)}/approve`, { approve: true }, 'Đã duyệt và cập nhật bảng giá.')}>Duyệt & Áp bảng giá</button>
              <button type="button" className="btn danger sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/price-change-requests/${encodeURIComponent(code)}/approve`, { approve: false, rejectReason: 'Từ chối từ màn hình chi tiết' }, 'Đã từ chối đề nghị đổi giá.')}>Từ chối</button>
            </>
          )}
        </>
      );
    }
    if (docType === 'price-quotes') {
      return (
        <>
          {status === 'Draft' && <button type="button" className="btn ghost sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/price-quote-requests/${encodeURIComponent(code)}/submit`, {}, 'Đã gửi duyệt đề nghị cung cấp giá.')}>Gửi duyệt</button>}
          {(status === 'Draft' || status === 'Submitted') && <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/price-quote-requests/${encodeURIComponent(code)}/approve-l1`, { approve: true }, 'Đã hoàn tất duyệt Cấp 1.')}>Duyệt Cấp 1 (L1)</button>}
          {status === 'Level1Approved' && <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/price-quote-requests/${encodeURIComponent(code)}/approve-l2`, { approve: true }, 'Đã duyệt Cấp 2 và ban hành giá.')}>Duyệt Cấp 2 (L2) & Ban hành</button>}
        </>
      );
    }
    if (docType === 'stock-out') {
      return (
        <>
          {(status === 'Draft' || status === 'Submitted') && <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/stock-out-orders/${encodeURIComponent(code)}/approve`, {}, 'Đã duyệt phiếu yêu cầu xuất kho.')}>Duyệt xuất kho</button>}
          {status === 'Approved' && <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/stock-out-orders/${encodeURIComponent(code)}/issue`, {}, 'Đã thực xuất kho & hạch toán sổ cái TK 632/156.')}>Thực xuất kho & Ghi sổ</button>}
        </>
      );
    }
    if (docType === 'shipping-notes') {
      return (
        <>
          {status === 'Created' && <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/shipping-notes/${encodeURIComponent(code)}/dispatch`, {}, 'Đã bàn giao đơn vị vận chuyển.')}>Giao vận chuyển</button>}
          {status !== 'Delivered' && <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/shipping-notes/${encodeURIComponent(code)}/deliver`, { podSignedBy: podSigner || 'Đại diện nhận hàng' }, 'Đã xác nhận giao hàng thành công (POD).')}>Xác nhận đã giao (POD)</button>}
        </>
      );
    }
    if (docType === 'purchase-invoices') {
      return status !== 'Posted' && data.doc?.matchStatus !== 'DiscrepancyBlocked' ? (
        <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/purchase-invoices/${encodeURIComponent(code)}/post-ap`, {}, 'Đã ghi sổ Công nợ phải trả NCC (TK 331) & Thuế đầu vào (TK 1331).')}>
          Ghi sổ Công nợ AP (TK 331)
        </button>
      ) : null;
    }
    if (docType === 'quotations') {
      return status !== 'ConvertedToOrder' ? (
        <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/v1/pppt/quotations/${encodeURIComponent(code)}/convert`, {}, 'Đã chuyển báo giá thành Đơn bán sỉ B2B.')}>
          → Chuyển thành Đơn bán sỉ
        </button>
      ) : null;
    }
    if (docType === 'import-logistics') {
      const shId = data.shipment?.id;
      return (
        <>
          {status === 'Planned' && <button type="button" className="btn ghost sm" disabled={busy} onClick={() => runAction(`/api/p2/import-shipments/${shId}/status`, { status: 'InTransit' }, 'Đã cập nhật chặng: Đang vận chuyển.')}>Đang vận chuyển</button>}
          {status === 'InTransit' && <button type="button" className="btn ghost sm" disabled={busy} onClick={() => runAction(`/api/p2/import-shipments/${shId}/status`, { status: 'Arrived' }, 'Đã cập nhật chặng: Đã cập cảng.')}>Đã cập cảng</button>}
          {status === 'Arrived' && <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/p2/import-shipments/${shId}/status`, { status: 'CustomsCleared' }, 'Đã thông quan lô hàng.')}>Đã thông quan</button>}
          {status === 'CustomsCleared' && <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/p2/import-shipments/${shId}/status`, { status: 'Received' }, 'Đã xác nhận nhận hàng tại kho.')}>Đã nhận kho</button>}
          {!data.shipment?.landedCostAllocated && (
            <button type="button" className="btn sm" disabled={busy} onClick={() => runAction(`/api/p2/import-shipments/${shId}/allocate-landed-cost`, {}, 'Đã phân bổ Landed Cost vào giá vốn bình quân & ghi sổ TK 1562/331.')}>
              Phân bổ Landed Cost
            </button>
          )}
        </>
      );
    }
    if (docType === 'recalls') {
      const rId = data.campaign?.id;
      return status !== 'Closed' ? (
        <button type="button" className="btn danger sm" disabled={busy} onClick={() => runAction(`/api/p2/recalls/${rId}/quarantine`, {}, 'Đã cách ly toàn bộ lô hàng lỗi sang kho Quarantine.')}>
          Cách ly tồn kho lô lỗi
        </button>
      ) : null;
    }
    if (docType === 'e-invoices') {
      const invId = data.invoice?.id;
      return status !== 'Cancelled' ? (
        <button type="button" className="btn danger sm" disabled={busy} onClick={() => runAction(`/api/p2/einvoices/${invId}/cancel?reason=${encodeURIComponent('Hủy từ màn hình chi tiết')}`, {}, 'Đã hủy hóa đơn điện tử.')}>
          Hủy HĐĐT
        </button>
      ) : null;
    }
    return null;
  })();

  const copyXml = async () => {
    if (!xmlText) return;
    try {
      await navigator.clipboard.writeText(xmlText);
      flash?.(true, 'Đã sao chép toàn bộ nội dung XML TT78 vào clipboard.');
    } catch {
      flash?.(false, 'Trình duyệt chặn sao chép tự động.');
    }
  };

  const downloadXml = () => {
    if (!xmlText) return;
    const blob = new Blob([xmlText], { type: 'application/xml;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `TT78-${docMeta.code || 'hoadon'}.xml`;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1500);
  };

  return (
    <div data-no-row-detail="true" style={{ paddingBottom: 72 }}>
      {/* WORKSPACE HEADER */}
      <div className="card" style={{ marginBottom: 14 }}>
        <div className="row" style={{ justifyContent: 'space-between', alignItems: 'flex-start', gap: 12 }}>
          <div style={{ minWidth: 0 }}>
            <div className="muted" style={{ marginBottom: 6, display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
              <Link to={cfg.listPath} style={{ color: 'var(--brand)', textDecoration: 'none', fontWeight: 600 }}>{cfg.listLabel}</Link>
              <span>/</span>
              <span>{cfg.shortLabel}</span>
              <span>/</span>
              <strong style={{ color: 'var(--text)' }}>{docMeta.code}</strong>
            </div>
            <div className="row" style={{ gap: 10 }}>
              <h2 style={{ margin: 0, fontSize: 20, fontWeight: 800 }}>
                {cfg.shortLabel}: <span className="mono" style={{ fontSize: 18 }}>{docMeta.code}</span>
              </h2>
              <StatusBadge status={docMeta.status} />
              {docType === 'purchase-invoices' && data.doc?.matchStatus && <StatusBadge status={data.doc.matchStatus} />}
            </div>
            <div className="muted" style={{ marginTop: 4 }}>
              {cfg.title} · Người tạo: <strong>{docMeta.obj?.createdBy || docMeta.obj?.issuedBy || 'Hệ thống'}</strong> · Ngày lập: <strong>{fmtDT(docMeta.obj?.createdAt || docMeta.obj?.issuedAt || docMeta.obj?.issuedDate)}</strong>
            </div>
          </div>

          <div className="row" style={{ gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn ghost sm" onClick={() => navigate(cfg.listPath)}>
              <ArrowLeft size={14} /> Quay lại danh sách
            </button>
            <button type="button" className="btn ghost sm" onClick={loadDetail} disabled={busy}>
              <RefreshCw size={14} /> Tải lại
            </button>
            <button type="button" className="btn ghost sm" onClick={handlePrintPdf}>
              <Printer size={14} /> In phiếu PDF A4
            </button>
            <button type="button" className="btn ghost sm" onClick={handleExportExcel}>
              <FileSpreadsheet size={14} /> Xuất Excel
            </button>
            {actionButtons}
          </div>
        </div>
      </div>

      {/* KPI STRIP */}
      <div className="kpi-grid">
        {kpis.map((k, idx) => (
          <div key={idx} className="kpi" style={{ cursor: 'default' }}>
            <div className="kpi-top">
              <span className="kpi-label">{k.label}</span>
              <span className="kpi-icon"><Layers size={16} /></span>
            </div>
            <div className="kpi-val">{k.val}</div>
            <div className="kpi-sub">{k.sub}</div>
          </div>
        ))}
      </div>

      {/* 3 STRUCTURED WORKSPACE TABS */}
      <div className="tabs" style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 14 }}>
        <button type="button" className={`btn sm ${tab === 'info' ? '' : 'ghost'}`} onClick={() => setTab('info')}>
          <FileText size={14} /> 1. Thông tin & Dòng phụ tùng ({lines.length})
        </button>
        <button type="button" className={`btn sm ${tab === 'ops' ? '' : 'ghost'}`} onClick={() => setTab('ops')}>
          <ShieldCheck size={14} /> {cfg.tab2Label}
        </button>
        <button type="button" className={`btn sm ${tab === 'audit' ? '' : 'ghost'}`} onClick={() => setTab('audit')}>
          <FileCode2 size={14} /> {cfg.tab3Label}
        </button>
      </div>

      {/* ======================== TAB 1: THÔNG TIN & DÒNG PHỤ TÙNG ======================== */}
      {tab === 'info' && (
        <>
          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>Thông tin định danh chứng từ</h3>
            {docType === 'price-changes' && (
              <KvGrid items={[
                { k: 'Số đề nghị', v: data.request?.requestNo },
                { k: 'Bảng giá áp dụng', v: `${data.request?.priceListCode} ${data.priceList ? `· ${data.priceList.name}` : ''}` },
                { k: 'Kênh bán hàng', v: data.channel?.name || data.request?.channelCode },
                { k: 'Ngày hiệu lực', v: fmtDate(data.request?.effectiveDate) },
                { k: 'Người lập', v: data.request?.createdBy },
                { k: 'Người duyệt', v: data.request?.approvedBy || 'Chưa duyệt' },
                { k: 'Lý do đổi giá', v: data.request?.reason || '—' },
              ]} />
            )}
            {docType === 'price-quotes' && (
              <KvGrid items={[
                { k: 'Số yêu cầu giá', v: data.request?.requestNo },
                { k: 'Đại lý đề nghị', v: `${data.request?.dealerCode} ${data.dealer ? `· ${data.dealer.name}` : ''}` },
                { k: 'Kênh bán', v: data.request?.channelCode },
                { k: 'Người lập', v: data.request?.createdBy },
                { k: 'Duyệt Cấp 1 (L1)', v: data.request?.level1ApprovedBy ? `${data.request.level1ApprovedBy} (${fmtDT(data.request.level1ApprovedAt)})` : 'Chờ duyệt' },
                { k: 'Duyệt Cấp 2 (L2)', v: data.request?.level2ApprovedBy ? `${data.request.level2ApprovedBy} (${fmtDT(data.request.level2ApprovedAt)})` : 'Chờ duyệt' },
                { k: 'Mục đích', v: data.request?.purpose || '—' },
              ]} />
            )}
            {docType === 'stock-out' && (
              <KvGrid items={[
                { k: 'Số phiếu xuất kho', v: data.orderNo },
                { k: 'Loại xuất kho', v: `${data.orderTypeCode} ${data.orderType ? `· ${data.orderType.name}` : ''}` },
                { k: 'Kho xuất', v: data.warehouseCode },
                { k: 'Chứng từ tham chiếu', v: data.refDocNo || '—' },
                { k: 'Người / Đơn vị nhận', v: data.receiverName },
                { k: 'Người duyệt', v: data.approvedBy || 'Chưa duyệt' },
                { k: 'Người xuất kho', v: data.issuedBy || 'Chưa xuất' },
                { k: 'Ghi chú', v: data.note || '—' },
              ]} />
            )}
            {docType === 'shipping-notes' && (
              <KvGrid items={[
                { k: 'Số phiếu vận chuyển', v: data.note?.noteNo },
                { k: 'Chứng từ gốc', v: `${data.note?.refType} · ${data.note?.refDocNo}` },
                { k: 'Kho xuất phát', v: data.note?.warehouseCode },
                { k: 'Đơn vị vận chuyển', v: `${data.note?.carrierName} (${data.note?.shipMethodCode})` },
                { k: 'Mã vận đơn', v: data.note?.trackingNo || '—' },
                { k: 'Tài xế / Biển số', v: `${data.note?.driverName || '—'} · ${data.note?.vehiclePlate || '—'}` },
                { k: 'Địa chỉ giao hàng', v: data.note?.destinationAddress },
                { k: 'Ký nhận POD', v: data.note?.podSignedBy ? `${data.note.podSignedBy} (${fmtDT(data.note.deliveredAt)})` : 'Chưa ký nhận' },
              ]} />
            )}
            {docType === 'purchase-invoices' && (
              <KvGrid items={[
                { k: 'Số chứng từ nội bộ', v: data.doc?.docNo },
                { k: 'Số hóa đơn NCC', v: `${data.doc?.supplierInvoiceSerial} · ${data.doc?.supplierInvoiceNo}` },
                { k: 'Nhà cung cấp', v: `${data.doc?.supplierCode} · ${data.doc?.supplierName}` },
                { k: 'Đơn mua hàng (PO)', v: data.doc?.poNo },
                { k: 'Phiếu nhập kho (GRN)', v: data.doc?.grnNo },
                { k: 'Ngày hóa đơn / Hạn TT', v: `${fmtDate(data.doc?.invoiceDate)} → ${fmtDate(data.doc?.dueDate)}` },
                { k: 'Người kiểm tra & Ghi sổ', v: data.doc?.verifiedBy || 'Chờ kế toán ghi sổ AP' },
              ]} />
            )}
            {docType === 'quotations' && (
              <KvGrid items={[
                { k: 'Số báo giá', v: data.quotation?.quoteNo },
                { k: 'Đại lý nhận báo giá', v: `${data.quotation?.dealerCode} ${data.dealer ? `· ${data.dealer.name}` : ''}` },
                { k: 'Loại đơn hàng', v: viStatus(data.quotation?.orderType) },
                { k: 'Bảng giá áp dụng', v: data.quotation?.priceListCode },
                { k: 'Hiệu lực đến ngày', v: fmtDate(data.quotation?.validUntil) },
                { k: 'Đơn bán sỉ đã chuyển', v: data.quotation?.convertedOrderNo || 'Chưa chuyển đơn' },
              ]} />
            )}
            {docType === 'sales-invoices' && (
              <KvGrid items={[
                { k: 'Số hóa đơn AR', v: data.invoice?.invoiceNo },
                { k: 'Đơn hàng bán sỉ gốc', v: data.invoice?.orderNo },
                { k: 'Đại lý mua hàng', v: `${data.invoice?.dealerCode} ${data.dealer ? `· ${data.dealer.name}` : ''}` },
                { k: 'Mã số thuế đại lý', v: data.dealer?.taxCode || '—' },
                { k: 'Ngày phát hành / Hạn TT', v: `${fmtDate(data.invoice?.issuedAt)} → ${fmtDate(data.invoice?.dueDate)}` },
                { k: 'Mã Cơ quan thuế', v: data.invoice?.taxAuthorityCode || 'Chưa cấp mã' },
              ]} />
            )}
            {docType === 'import-logistics' && (
              <KvGrid items={[
                { k: 'Mã lô nhập khẩu (ASN)', v: data.shipment?.shipmentCode },
                { k: 'Nhà cung cấp', v: data.supplier ? `${data.supplier.code} · ${data.supplier.name}` : `#${data.shipment?.supplierId}` },
                { k: 'Đơn mua hàng (PO)', v: data.po?.poNo || 'Không gắn PO' },
                { k: 'Số vận đơn (B/L)', v: data.shipment?.billOfLadingNo || '—' },
                { k: 'Số Container', v: data.shipment?.containerNo || '—' },
                { k: 'Tàu / Chuyến bay', v: data.shipment?.vesselOrFlight || '—' },
                { k: 'ETA / Ngày nhận kho', v: `${fmtDate(data.shipment?.etaDate)} · ${fmtDate(data.shipment?.receivedDate)}` },
                { k: 'Ghi chú hành trình', v: data.shipment?.notes || '—' },
              ]} />
            )}
            {docType === 'recalls' && (
              <KvGrid items={[
                { k: 'Mã chiến dịch thu hồi', v: data.campaign?.recallCode },
                { k: 'Tiêu đề chiến dịch', v: data.campaign?.title },
                { k: 'Phụ tùng bị ảnh hưởng', v: `${data.campaign?.partCode} ${data.part ? `· ${data.part.name}` : ''}` },
                { k: 'Mẫu số lô (Lot Pattern)', v: data.campaign?.affectedLotPattern },
                { k: 'Mức độ nghiêm trọng', v: data.campaign?.severity },
                { k: 'Kho cách ly đích', v: data.quarantineWarehouse?.code || 'KHO-PT01 (Q-RECALL)' },
                { k: 'Thông báo kỹ thuật', v: data.campaign?.notes || '—' },
              ]} />
            )}
            {docType === 'e-invoices' && (
              <KvGrid items={[
                { k: 'Số hóa đơn TT78', v: data.invoice?.invoiceNo },
                { k: 'Mẫu số / Ký hiệu', v: `${data.invoice?.formNo}${data.invoice?.invoiceSeries}` },
                { k: 'Đơn vị bán hàng', v: data.config ? `${data.config.sellerName} (MST ${data.config.sellerTaxCode})` : 'Công ty Phân phối Phụ tùng Chính hãng VinaCore' },
                { k: 'Đơn vị mua hàng', v: data.invoice?.buyerName },
                { k: 'MST bên mua', v: data.invoice?.buyerTaxCode || '—' },
                { k: 'Địa chỉ bên mua', v: data.invoice?.buyerAddress || '—' },
                { k: 'Mã Cơ quan thuế', v: data.invoice?.taxAuthorityCode || 'Chưa cấp mã' },
                { k: 'Chứng thư số ký', v: data.cert ? `${data.cert.issuerCa} · ${data.cert.serialNumber}` : 'Mặc định' },
              ]} />
            )}
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 12 }}>
              {docType === 'recalls' ? 'Danh sách lô tồn kho thuộc diện thu hồi' : `Chi tiết dòng phụ tùng (${lines.length} dòng)`}
            </h3>

            {docType === 'recalls' ? (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Kho</th>
                      <th>Kệ Bin</th>
                      <th>Số lô</th>
                      <th>Tình trạng</th>
                      <th className="right">Tồn kho</th>
                      <th className="right">Đang giữ chỗ</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(data.affectedBins || []).length === 0 ? (
                      <tr><td colSpan={6} className="muted" style={{ textAlign: 'center', padding: 18 }}>Không còn tồn kho khớp mẫu lô {data.campaign?.affectedLotPattern}.</td></tr>
                    ) : (data.affectedBins || []).map((b, i) => (
                      <tr key={b.id || i}>
                        <td className="mono">{b.warehouseCode}</td>
                        <td className="mono"><strong>{b.binCode}</strong></td>
                        <td className="mono">{b.lotNo}</td>
                        <td><StatusBadge status={b.stockCondition} /></td>
                        <td className="right tnum"><strong>{fmtNum(b.qtyOnHand)}</strong></td>
                        <td className="right tnum">{fmtNum(b.qtyReserved)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : (
              <div className="table-wrap">
                <table>
                  <thead>
                    {docType === 'price-changes' && (
                      <tr><th>#</th><th>Mã SKU</th><th>Tên phụ tùng</th><th className="right">Giá cũ</th><th className="right">Giá mới trước VAT</th><th className="right">VAT</th><th className="right">Giá mới sau VAT</th><th className="right">Biến động</th></tr>
                    )}
                    {docType === 'price-quotes' && (
                      <tr><th>#</th><th>Mã SKU</th><th>Tên phụ tùng</th><th className="right">SL</th><th className="right">Giá vốn</th><th className="right">Giá đề xuất</th><th className="right">Giá duyệt</th><th className="right">Biên LN</th></tr>
                    )}
                    {docType === 'stock-out' && (
                      <tr><th>#</th><th>Mã SKU</th><th>Tên phụ tùng</th><th>Vị trí kệ</th><th className="right">SL yêu cầu</th><th className="right">SL thực xuất</th><th className="right">Đơn giá vốn</th><th className="right">Thành tiền</th></tr>
                    )}
                    {docType === 'shipping-notes' && (
                      <tr><th>#</th><th>Mã SKU</th><th>Tên phụ tùng</th><th className="right">Số lượng</th><th className="right">Trọng lượng (kg)</th></tr>
                    )}
                    {docType === 'purchase-invoices' && (
                      <tr><th>#</th><th>Mã SKU</th><th>Tên phụ tùng</th><th className="right">SL PO</th><th className="right">SL GRN đạt</th><th className="right">SL HĐ</th><th className="right">Đơn giá PO</th><th className="right">Đơn giá HĐ</th><th className="right">VAT</th><th className="right">Tổng dòng</th><th>Đối khớp</th></tr>
                    )}
                    {docType === 'quotations' && (
                      <tr><th>#</th><th>Mã SKU</th><th>Tên phụ tùng</th><th className="right">SL</th><th className="right">Giá niêm yết</th><th className="right">CK %</th><th className="right">Đơn giá Net</th><th className="right">Thành tiền</th></tr>
                    )}
                    {docType === 'sales-invoices' && (
                      <tr><th>#</th><th>Mã SKU</th><th>Tên phụ tùng</th><th className="right">SL</th><th className="right">Đơn giá bán</th><th className="right">Chiết khấu</th><th className="right">Thành tiền</th></tr>
                    )}
                    {docType === 'import-logistics' && (
                      <tr><th>#</th><th>Mã SKU</th><th>Tên phụ tùng</th><th>Kiện / Pallet</th><th className="right">SL dự kiến</th><th className="right">SL nhận</th><th className="right">Đơn giá FOB</th><th className="right">Giá vốn Landed</th></tr>
                    )}
                    {docType === 'e-invoices' && (
                      <tr><th>STT</th><th>Mã SKU</th><th>Tên hàng hóa, dịch vụ</th><th>ĐVT</th><th className="right">SL</th><th className="right">Đơn giá</th><th className="right">Thuế suất</th><th className="right">Thành tiền</th></tr>
                    )}
                  </thead>
                  <tbody>
                    {lines.length === 0 ? (
                      <tr><td colSpan={11} className="muted" style={{ textAlign: 'center', padding: 18 }}>Chứng từ chưa có dòng phụ tùng chi tiết.</td></tr>
                    ) : lines.map((l, idx) => {
                      if (docType === 'price-changes') {
                        return (
                          <tr key={l.id || idx}>
                            <td className="mono">{idx + 1}</td>
                            <td className="mono"><strong>{l.partSku}</strong></td>
                            <td>{l.partName}</td>
                            <td className="right tnum">{fmtMoney(l.oldPrice)}</td>
                            <td className="right tnum"><strong>{fmtMoney(l.newPriceBeforeVat)}</strong></td>
                            <td className="right tnum">{l.vatRate}%</td>
                            <td className="right tnum" style={{ color: 'var(--brand)', fontWeight: 700 }}>{fmtMoney(l.newPriceAfterVat)}</td>
                            <td className="right tnum"><span className={`badge ${Number(l.changePct) >= 0 ? 'info' : 'warning'}`}>{Number(l.changePct) >= 0 ? '+' : ''}{l.changePct}%</span></td>
                          </tr>
                        );
                      }
                      if (docType === 'price-quotes') {
                        return (
                          <tr key={l.id || idx}>
                            <td className="mono">{idx + 1}</td>
                            <td className="mono"><strong>{l.partSku}</strong></td>
                            <td>{l.partName}</td>
                            <td className="right tnum">{fmtNum(l.qty)}</td>
                            <td className="right tnum">{fmtMoney(l.costPrice)}</td>
                            <td className="right tnum">{fmtMoney(l.proposedPrice)}</td>
                            <td className="right tnum" style={{ color: 'var(--brand)', fontWeight: 700 }}>{fmtMoney(l.approvedPrice)}</td>
                            <td className="right tnum"><span className={`badge ${Number(l.marginPct) >= 15 ? 'success' : 'warning'}`}>{l.marginPct}%</span></td>
                          </tr>
                        );
                      }
                      if (docType === 'stock-out') {
                        return (
                          <tr key={l.id || idx}>
                            <td className="mono">{idx + 1}</td>
                            <td className="mono"><strong>{l.partSku}</strong></td>
                            <td>{l.partName}</td>
                            <td className="mono">{l.binCode}</td>
                            <td className="right tnum">{fmtNum(l.requestedQty)}</td>
                            <td className="right tnum"><strong>{fmtNum(l.issuedQty)}</strong></td>
                            <td className="right tnum">{fmtMoney(l.unitCost)}</td>
                            <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.lineTotal)}</td>
                          </tr>
                        );
                      }
                      if (docType === 'shipping-notes') {
                        return (
                          <tr key={l.id || idx}>
                            <td className="mono">{idx + 1}</td>
                            <td className="mono"><strong>{l.partSku}</strong></td>
                            <td>{l.partName}</td>
                            <td className="right tnum"><strong>{fmtNum(l.qty)}</strong></td>
                            <td className="right tnum">{Number(l.weightKg || 0).toFixed(1)} kg</td>
                          </tr>
                        );
                      }
                      if (docType === 'purchase-invoices') {
                        return (
                          <tr key={l.id || idx}>
                            <td className="mono">{idx + 1}</td>
                            <td className="mono"><strong>{l.partSku}</strong></td>
                            <td>{l.partName}</td>
                            <td className="right tnum">{fmtNum(l.poQty)}</td>
                            <td className="right tnum">{fmtNum(l.grnAcceptedQty)}</td>
                            <td className="right tnum"><strong>{fmtNum(l.invoiceQty)}</strong></td>
                            <td className="right tnum">{fmtMoney(l.poUnitCost)}</td>
                            <td className="right tnum"><strong>{fmtMoney(l.invoiceUnitCost)}</strong></td>
                            <td className="right tnum">{l.vatRate}%</td>
                            <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.lineTotal)}</td>
                            <td><span className={`badge ${l.isMatched ? 'success' : 'danger'}`}>{l.isMatched ? 'Khớp 3 chiều' : 'Lệch số liệu'}</span></td>
                          </tr>
                        );
                      }
                      if (docType === 'quotations') {
                        return (
                          <tr key={l.id || idx}>
                            <td className="mono">{idx + 1}</td>
                            <td className="mono"><strong>{l.sku}</strong></td>
                            <td>{l.partName}</td>
                            <td className="right tnum">{fmtNum(l.qty)}</td>
                            <td className="right tnum">{fmtMoney(l.listPrice)}</td>
                            <td className="right tnum">{l.discountPct}%</td>
                            <td className="right tnum">{fmtMoney(l.netPrice)}</td>
                            <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.lineTotal)}</td>
                          </tr>
                        );
                      }
                      if (docType === 'sales-invoices') {
                        return (
                          <tr key={l.id || idx}>
                            <td className="mono">{idx + 1}</td>
                            <td className="mono"><strong>{l.sku}</strong></td>
                            <td>{l.name}</td>
                            <td className="right tnum">{fmtNum(l.qty)}</td>
                            <td className="right tnum">{fmtMoney(l.unitPrice)}</td>
                            <td className="right tnum">{l.discountPct || 0}%</td>
                            <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.lineTotal)}</td>
                          </tr>
                        );
                      }
                      if (docType === 'import-logistics') {
                        return (
                          <tr key={l.id || idx}>
                            <td className="mono">{idx + 1}</td>
                            <td className="mono"><strong>{l.partCode}</strong></td>
                            <td>{l.partName}</td>
                            <td className="mono">{l.boxOrPalletNo || '—'}</td>
                            <td className="right tnum">{fmtNum(l.expectedQty)}</td>
                            <td className="right tnum"><strong>{fmtNum(l.receivedQty)}</strong></td>
                            <td className="right tnum">{fmtMoney(l.unitFobPrice)}</td>
                            <td className="right tnum" style={{ color: 'var(--brand)', fontWeight: 700 }}>{fmtMoney(l.allocatedLandedUnitCost)}</td>
                          </tr>
                        );
                      }
                      return (
                        <tr key={idx}>
                          <td className="mono">{l.stt ?? idx + 1}</td>
                          <td className="mono"><strong>{l.partSku || '—'}</strong></td>
                          <td>{l.partName || '—'}</td>
                          <td>{l.unit || 'Cái'}</td>
                          <td className="right tnum">{fmtNum(l.qty)}</td>
                          <td className="right tnum">{fmtMoney(l.unitPrice)}</td>
                          <td className="right">{l.vatRate || '8%'}</td>
                          <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.lineTotal)}</td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}

      {/* ======================== TAB 2: ĐỐI CHIẾU 3 CHIỀU / PHÊ DUYỆT / LÔ & KHO ======================== */}
      {tab === 'ops' && (
        <div className="card">
          {docType === 'purchase-invoices' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Đối chiếu 3 chiều tự động: PO ↔ GRN ↔ Hóa đơn NCC</h3>
              <Stepper steps={[
                { title: `Đơn mua hàng ${data.doc?.poNo}`, meta: `Giá trị PO: ${fmtMoney(data.threeWaySummary?.poSubtotal)}`, state: data.po ? 'done' : 'active' },
                { title: `Phiếu nhập kho ${data.doc?.grnNo}`, meta: `Giá trị IQC đạt: ${fmtMoney(data.threeWaySummary?.grnAcceptedSubtotal)}`, state: data.grn ? 'done' : 'active' },
                { title: `Hóa đơn NCC ${data.doc?.supplierInvoiceNo}`, meta: `Tiền hàng HĐ: ${fmtMoney(data.doc?.subtotal)}`, state: data.doc?.matchStatus === 'DiscrepancyBlocked' ? 'error' : 'done' },
                { title: 'Ghi sổ Công nợ AP 331', meta: data.doc?.postedAt ? `Đã ghi sổ ${fmtDT(data.doc.postedAt)}` : 'Sẵn sàng hạch toán TK 156/1331/331', state: data.doc?.status === 'Posted' ? 'done' : (data.doc?.matchStatus === 'DiscrepancyBlocked' ? 'error' : 'active') },
              ]} />
              {data.doc?.matchStatus === 'DiscrepancyBlocked' ? (
                <div className="flash err">
                  <span><AlertTriangle size={15} style={{ verticalAlign: 'middle', marginRight: 6 }} /> Chứng từ đang bị CHẶN (DiscrepancyBlocked) do sai lệch số lượng hoặc chênh lệch đơn giá vượt ngưỡng 0,5%. Không thể ghi sổ AP 331 cho đến khi điều chỉnh.</span>
                </div>
              ) : (
                <div className="flash ok">
                  <span><CheckCircle2 size={15} style={{ verticalAlign: 'middle', marginRight: 6 }} /> Tất cả {data.threeWaySummary?.matchedLineCount ?? lines.length} dòng hàng đều khớp 3 chiều trong dung sai ≤ 0,5%.</span>
                </div>
              )}
            </>
          )}

          {docType === 'price-quotes' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Luồng phê duyệt 2 cấp (Người lập ≠ Duyệt Cấp 1 ≠ Duyệt Cấp 2)</h3>
              <Stepper steps={[
                { title: 'Lập đề nghị giá', meta: `${data.request?.createdBy} · ${fmtDT(data.request?.createdAt)}`, state: 'done' },
                { title: 'Duyệt Cấp 1 (Kinh doanh / Mua hàng)', meta: data.request?.level1ApprovedBy ? `${data.request.level1ApprovedBy} · ${fmtDT(data.request.level1ApprovedAt)}` : 'Đang chờ duyệt L1', state: data.request?.level1ApprovedBy ? 'done' : 'active' },
                { title: 'Duyệt Cấp 2 (Kế toán trưởng / GĐ)', meta: data.request?.level2ApprovedBy ? `${data.request.level2ApprovedBy} · ${fmtDT(data.request.level2ApprovedAt)}` : 'Chờ sau khi hoàn tất L1', state: data.request?.level2ApprovedBy ? 'done' : (data.request?.level1ApprovedBy ? 'active' : 'pending') },
                { title: 'Ban hành giá đại lý', meta: data.request?.status === 'Published' ? 'Đã ban hành chính thức' : 'Chưa ban hành', state: data.request?.status === 'Published' ? 'done' : 'pending' },
              ]} />
            </>
          )}

          {docType === 'price-changes' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Quy trình kiểm soát Maker ≠ Checker</h3>
              <Stepper steps={[
                { title: 'Lập đề nghị đổi giá', meta: `${data.request?.createdBy} · ${fmtDT(data.request?.createdAt)}`, state: 'done' },
                { title: 'Trình duyệt giá', meta: data.request?.status === 'Draft' ? 'Chưa gửi duyệt' : 'Đã trình duyệt', state: data.request?.status === 'Draft' ? 'active' : 'done' },
                { title: 'Phê duyệt & Tự động áp bảng giá', meta: data.request?.approvedBy ? `${data.request.approvedBy} · ${fmtDT(data.request.approvedAt)}` : 'Chờ người duyệt khác người lập', state: data.request?.status === 'Approved' ? 'done' : (data.request?.status === 'Rejected' ? 'error' : 'active') },
              ]} />
            </>
          )}

          {docType === 'stock-out' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Tiến độ xuất kho & Thẻ kho phát sinh ({(data.movements || []).length})</h3>
              <Stepper steps={[
                { title: 'Lập lệnh xuất kho', meta: `${data.createdBy} · ${fmtDT(data.createdAt)}`, state: 'done' },
                { title: 'Trưởng kho duyệt (Maker ≠ Checker)', meta: data.approvedBy ? `${data.approvedBy} · ${fmtDT(data.approvedAt)}` : 'Đang chờ duyệt', state: data.approvedBy ? 'done' : 'active' },
                { title: 'Thực xuất kho & Ghi sổ TK 632/156', meta: data.issuedBy ? `${data.issuedBy} · ${fmtDT(data.issuedAt)}` : 'Chưa thực xuất', state: data.status === 'Issued' ? 'done' : (data.approvedBy ? 'active' : 'pending') },
              ]} />
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Thời điểm</th><th>Mã SKU</th><th>Kho / Kệ</th><th className="right">SL thay đổi</th><th className="right">Tồn sau GD</th><th>Ghi chú</th></tr></thead>
                  <tbody>
                    {(data.movements || []).length === 0 ? (
                      <tr><td colSpan={6} className="muted" style={{ textAlign: 'center', padding: 16 }}>Chưa phát sinh giao dịch thẻ kho (phiếu chưa thực xuất).</td></tr>
                    ) : (data.movements || []).map((m, i) => (
                      <tr key={m.id || i}>
                        <td>{fmtDT(m.at)}</td>
                        <td className="mono"><strong>{m.sku}</strong></td>
                        <td className="mono">{m.warehouseCode} / {m.binCode || '—'}</td>
                        <td className="right tnum">{fmtNum(m.qty)}</td>
                        <td className="right tnum">{fmtNum(m.balanceAfter)}</td>
                        <td>{m.note}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </>
          )}

          {docType === 'shipping-notes' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Chặng vận chuyển, Ký nhận POD & Khiếu nại OS&D</h3>
              <Stepper steps={[
                { title: 'Khởi tạo phiếu vận chuyển', meta: `${data.note?.createdBy} · ${fmtDT(data.note?.createdAt)}`, state: 'done' },
                { title: 'Bàn giao ĐVVC', meta: data.note?.dispatchedAt ? fmtDT(data.note.dispatchedAt) : 'Chờ bàn giao', state: data.note?.dispatchedAt ? 'done' : 'active' },
                { title: 'Ký nhận POD thành công', meta: data.note?.podSignedBy ? `${data.note.podSignedBy} · ${fmtDT(data.note.deliveredAt)}` : 'Chờ ký nhận POD', state: data.note?.status === 'Delivered' ? 'done' : (data.note?.dispatchedAt ? 'active' : 'pending') },
              ]} />
              {data.note?.status !== 'Delivered' && (
                <div className="filter-bar">
                  <div className="f-item">
                    <label>Họ tên người ký nhận POD</label>
                    <input value={podSigner} onChange={(e) => setPodSigner(e.target.value)} />
                  </div>
                  <button type="button" className="btn" disabled={busy} onClick={() => runAction(`/api/v1/pppt/shipping-notes/${encodeURIComponent(data.note.noteNo)}/deliver`, { podSignedBy: podSigner }, 'Đã xác nhận giao hàng & lưu chữ ký POD.')}>
                    <Truck size={14} /> Xác nhận ký nhận POD
                  </button>
                </div>
              )}
              <div className="section-h">Khiếu nại thừa / thiếu / hư hỏng liên quan ({(data.osdClaims || []).length})</div>
              {(data.osdClaims || []).length === 0 ? (
                <div className="muted">Không có khiếu nại sai lệch nào cho phiếu vận chuyển này.</div>
              ) : (
                <div className="table-wrap">
                  <table>
                    <thead><tr><th>Mã khiếu nại</th><th>Mã SKU</th><th>Loại</th><th className="right">SL</th><th className="right">Giá trị</th><th>Trạng thái</th></tr></thead>
                    <tbody>
                      {data.osdClaims.map((c) => (
                        <tr key={c.id}><td className="mono">{c.claimNo}</td><td className="mono">{c.partSku}</td><td><StatusBadge status={c.claimType} /></td><td className="right">{c.claimQty}</td><td className="right">{fmtMoney(c.claimValue)}</td><td><StatusBadge status={c.status} /></td></tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </>
          )}

          {docType === 'quotations' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Tóm tắt chính sách giá & Trạng thái chuyển đơn bán sỉ</h3>
              <Stepper steps={[
                { title: 'Lập & áp bảng giá tự động', meta: `${data.quotation?.priceListCode} · CK ${fmtMoney(data.quotation?.discountTotal)}`, state: 'done' },
                { title: 'Gửi báo giá đại lý', meta: `Hiệu lực đến ${fmtDate(data.quotation?.validUntil)}`, state: 'done' },
                { title: 'Chuyển thành Đơn bán sỉ (SO)', meta: data.quotation?.convertedOrderNo ? `Đã chuyển: ${data.quotation.convertedOrderNo}` : 'Sẵn sàng chuyển đổi 1 chạm', state: data.quotation?.status === 'ConvertedToOrder' ? 'done' : 'active' },
              ]} />
            </>
          )}

          {docType === 'sales-invoices' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Ghi nhận thu công nợ phải thu (Nợ 112 / Có 131)</h3>
              {Number(data.invoice?.remaining || 0) > 0 && (
                <div className="filter-bar">
                  <div className="f-item">
                    <label>Số tiền thu (VNĐ)</label>
                    <input type="number" min="1" value={payAmount} onChange={(e) => setPayAmount(e.target.value)} />
                  </div>
                  <div className="f-item">
                    <label>Phương thức</label>
                    <select value={payMethod} onChange={(e) => setPayMethod(e.target.value)}>
                      <option value="BankTransfer">Chuyển khoản (TK 112)</option>
                      <option value="VietQR">VietQR</option>
                      <option value="Cash">Tiền mặt</option>
                    </select>
                  </div>
                  <div className="f-item">
                    <label>Số tham chiếu UNC</label>
                    <input value={payRef} onChange={(e) => setPayRef(e.target.value)} placeholder="VD: FT260301..." />
                  </div>
                  <button
                    type="button"
                    className="btn"
                    disabled={busy}
                    onClick={() => runAction('/api/v1/pppt/dealer-receipts', {
                      dealerCode: data.invoice.dealerCode,
                      invoiceNo: data.invoice.invoiceNo,
                      amount: Number(payAmount || 0),
                      paymentMethod: payMethod,
                      bankRef: payRef || null,
                    }, 'Đã ghi nhận phiếu thu công nợ AR và cập nhật dư nợ đại lý.')}
                  >
                    + Ghi nhận thu tiền
                  </button>
                </div>
              )}

              <div className="section-h">Lịch sử Phiếu thu đại lý ({(data.receipts || []).length})</div>
              <div className="table-wrap" style={{ marginBottom: 14 }}>
                <table>
                  <thead><tr><th>Số phiếu thu</th><th>Hóa đơn</th><th>Phương thức</th><th>Mã UNC</th><th className="right">Số tiền thu</th><th>Ngày thu</th></tr></thead>
                  <tbody>
                    {(data.receipts || []).length === 0 ? (
                      <tr><td colSpan={6} className="muted" style={{ textAlign: 'center', padding: 14 }}>Chưa phát sinh phiếu thu cho hóa đơn này.</td></tr>
                    ) : (data.receipts || []).map((r) => (
                      <tr key={r.id}><td className="mono"><strong>{r.receiptNo}</strong></td><td className="mono">{r.invoiceNo || 'FIFO'}</td><td>{r.paymentMethod}</td><td className="mono">{r.bankRef || '—'}</td><td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(r.amount)}</td><td>{fmtDT(r.paidAt)}</td></tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <div className="section-h">Phiếu giảm trừ công nợ / Credit Note ({(data.creditNotes || []).length})</div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Số Credit Note</th><th>Phiếu RMA</th><th>Lý do</th><th className="right">Giá trị giảm trừ</th><th>Ngày lập</th></tr></thead>
                  <tbody>
                    {(data.creditNotes || []).length === 0 ? (
                      <tr><td colSpan={5} className="muted" style={{ textAlign: 'center', padding: 14 }}>Không có phiếu giảm trừ công nợ.</td></tr>
                    ) : (data.creditNotes || []).map((c) => (
                      <tr key={c.id}><td className="mono"><strong>{c.creditNoteNo}</strong></td><td className="mono">{c.rmaNo}</td><td>{c.reason}</td><td className="right tnum">{fmtMoney(c.amount)}</td><td>{fmtDT(c.issuedAt)}</td></tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </>
          )}

          {docType === 'import-logistics' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Hành trình Lô nhập khẩu & Cơ cấu chi phí Landed Cost</h3>
              <Stepper steps={['Planned', 'InTransit', 'Arrived', 'CustomsCleared', 'Received'].map((st) => {
                const order = ['Planned', 'InTransit', 'Arrived', 'CustomsCleared', 'Received'];
                const curIdx = order.indexOf(data.shipment?.status || 'Planned');
                const myIdx = order.indexOf(st);
                return {
                  title: viStatus(st),
                  meta: myIdx <= curIdx ? 'Đã đạt mốc' : 'Chặng kế tiếp',
                  state: myIdx < curIdx ? 'done' : myIdx === curIdx ? 'active' : 'pending',
                };
              })} />
              <KvGrid items={[
                { k: 'Tổng giá trị FOB', v: fmtMoney(data.shipment?.totalFobValue) },
                { k: 'Cước vận tải quốc tế', v: fmtMoney(data.shipment?.freightCost) },
                { k: 'Bảo hiểm hàng hóa', v: fmtMoney(data.shipment?.insuranceCost) },
                { k: 'Thuế nhập khẩu', v: fmtMoney(data.shipment?.importDutyCost) },
                { k: 'Phí cảng & làm hàng', v: fmtMoney(data.shipment?.portHandlingCost) },
                { k: 'Tổng giá vốn Landed Cost', v: <strong style={{ color: 'var(--brand)' }}>{fmtMoney(data.shipment?.totalLandedCost)}</strong> },
              ]} />
              {!data.shipment?.landedCostAllocated && (
                <div className="filter-bar">
                  <div className="f-item">
                    <label>Bổ sung khoản chi phí nhập khẩu</label>
                    <select value={extraCostType} onChange={(e) => setExtraCostType(e.target.value)}>
                      <option value="Cước vận tải quốc tế">Cước vận tải quốc tế</option>
                      <option value="Thuế nhập khẩu">Thuế nhập khẩu</option>
                      <option value="Bảo hiểm hàng hóa">Bảo hiểm hàng hóa</option>
                      <option value="Phí cảng & làm hàng">Phí cảng & làm hàng</option>
                    </select>
                  </div>
                  <div className="f-item">
                    <label>Số tiền (VNĐ)</label>
                    <input type="number" min="1" value={extraCostAmt} onChange={(e) => setExtraCostAmt(e.target.value)} />
                  </div>
                  <div className="f-item">
                    <label>Ghi chú</label>
                    <input value={extraCostNote} onChange={(e) => setExtraCostNote(e.target.value)} />
                  </div>
                  <button
                    type="button"
                    className="btn ghost"
                    disabled={busy}
                    onClick={() => runAction('/api/p2/landed-costs', {
                      shipmentNo: data.shipment.shipmentCode,
                      costType: extraCostType,
                      amount: Number(extraCostAmt || 0),
                      note: extraCostNote,
                    }, 'Đã ghi nhận thêm chi phí nhập khẩu vào lô.')}
                  >
                    + Ghi nhận chi phí
                  </button>
                </div>
              )}
            </>
          )}

          {docType === 'recalls' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Danh sách Lô sản xuất (PartLots) bị ảnh hưởng</h3>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Số lô</th><th>Mã SKU</th><th>Nhà cung cấp</th><th>Phiếu GRN</th><th>Ngày SX</th><th>Hạn sử dụng</th><th>Trạng thái lô</th></tr></thead>
                  <tbody>
                    {(data.affectedLots || []).length === 0 ? (
                      <tr><td colSpan={7} className="muted" style={{ textAlign: 'center', padding: 16 }}>Chưa có bản ghi lô sản xuất khớp mẫu {data.campaign?.affectedLotPattern}.</td></tr>
                    ) : (data.affectedLots || []).map((lot) => (
                      <tr key={lot.id}>
                        <td className="mono"><strong>{lot.lotNo}</strong></td>
                        <td className="mono">{lot.partSku}</td>
                        <td>{lot.supplierCode || '—'}</td>
                        <td className="mono">{lot.grnNo || '—'}</td>
                        <td>{fmtDate(lot.manufacturedDate)}</td>
                        <td>{fmtDate(lot.expiryDate)}</td>
                        <td><StatusBadge status={lot.status} /></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </>
          )}

          {docType === 'e-invoices' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Kiểm định 8 tiêu chí Thông tư 78 & Chứng thư số XAdES-BES</h3>
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 10, marginBottom: 16 }}>
                {(data.xmlChecks || []).map((ck, i) => (
                  <div key={i} style={{ padding: '10px 12px', borderRadius: 9, border: `1px solid ${ck.ok ? '#a7f3d0' : '#fecaca'}`, background: ck.ok ? '#ecfdf5' : '#fef2f2', display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8 }}>
                    <span style={{ fontSize: 12.8, fontWeight: 600, color: '#0f172a' }}>{ck.name}</span>
                    <span className={`badge ${ck.ok ? 'success' : 'danger'}`}>{ck.ok ? 'ĐẠT' : 'LỖI'}</span>
                  </div>
                ))}
              </div>
              <KvGrid items={[
                { k: 'Chữ ký số SHA-256', v: <span className="mono">{data.invoice?.signedHashSha256 || '—'}</span> },
                { k: 'Mã CQT cấp', v: <span className="mono">{data.invoice?.taxAuthorityCode || 'Chưa cấp'}</span> },
                { k: 'Nhà cung cấp CA', v: data.cert?.issuerCa || 'VNPT-CA' },
                { k: 'Serial chứng thư số', v: <span className="mono">{data.cert?.serialNumber || '—'}</span> },
              ]} />
            </>
          )}
        </div>
      )}

      {/* ======================== TAB 3: CHỨNG TỪ XML TT78 / NHẬT KÝ ======================== */}
      {tab === 'audit' && (
        <div className="card">
          {(docType === 'e-invoices' || (docType === 'sales-invoices' && xmlText)) && (
            <div style={{ marginBottom: 18 }}>
              <div className="card-header">
                <div>
                  <h3 className="card-title">Trình kiểm tra XML Hóa đơn điện tử chuẩn TT78 2.1.0</h3>
                  <div className="muted">Cấu trúc &lt;HDon&gt; kèm &lt;DSHHDVu&gt;, &lt;TgTTTBChu&gt; và chữ ký số &lt;DSCKS&gt; XAdES-BES</div>
                </div>
                <div className="row" style={{ gap: 8 }}>
                  <button type="button" className="btn ghost sm" onClick={copyXml}><ClipboardCopy size={14} /> Sao chép XML</button>
                  <button type="button" className="btn ghost sm" onClick={downloadXml}><Download size={14} /> Tải tệp .xml</button>
                  <button type="button" className="btn sm" onClick={handlePrintPdf}><Printer size={14} /> Xem & In PDF A4</button>
                </div>
              </div>
              <pre style={{ background: '#0f172a', color: '#e2e8f0', padding: 14, borderRadius: 10, overflowX: 'auto', maxHeight: 420, fontSize: 12, lineHeight: 1.55, margin: 0 }}>
                {xmlText || 'Chưa có dữ liệu XML TT78 cho chứng từ này.'}
              </pre>
            </div>
          )}

          {docType === 'import-logistics' && data.shipment?.packingListJson && (
            <div style={{ marginBottom: 18 }}>
              <h3 className="card-title" style={{ marginBottom: 8 }}>Packing List JSON lưu trữ</h3>
              <pre style={{ background: '#f8fafc', border: '1px solid var(--border)', padding: 12, borderRadius: 8, overflowX: 'auto', fontSize: 12, margin: 0 }}>
                {data.shipment.packingListJson}
              </pre>
            </div>
          )}

          <h3 className="card-title" style={{ marginBottom: 10 }}>Bút toán Sổ cái kế toán liên quan ({journals.length})</h3>
          <div className="table-wrap" style={{ marginBottom: 16 }}>
            <table>
              <thead>
                <tr><th>Số bút toán</th><th>Kỳ</th><th>Nghiệp vụ</th><th>TK Nợ</th><th>TK Có</th><th className="right">Số tiền</th><th>Diễn giải</th><th>Thời điểm</th></tr>
              </thead>
              <tbody>
                {journals.length === 0 ? (
                  <tr><td colSpan={8} className="muted" style={{ textAlign: 'center', padding: 16 }}>Chưa phát sinh bút toán Sổ cái (GL) cho chứng từ này.</td></tr>
                ) : journals.map((j) => (
                  <tr key={j.id}>
                    <td className="mono"><strong>{j.journalNo}</strong></td>
                    <td className="mono">{j.periodYm}</td>
                    <td>{j.refType}</td>
                    <td className="mono"><strong>{j.debitAccount}</strong></td>
                    <td className="mono"><strong>{j.creditAccount}</strong></td>
                    <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(j.amount)}</td>
                    <td>{j.description}</td>
                    <td>{fmtDT(j.postedAt)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {docType === 'recalls' && (
            <>
              <h3 className="card-title" style={{ marginBottom: 10 }}>Nhật ký dịch chuyển kho cách ly ({(data.movements || []).length})</h3>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Thời điểm</th><th>Loại GD</th><th>Kho / Kệ</th><th className="right">Số lượng</th><th>Diễn giải</th></tr></thead>
                  <tbody>
                    {(data.movements || []).length === 0 ? (
                      <tr><td colSpan={5} className="muted" style={{ textAlign: 'center', padding: 14 }}>Chưa thực hiện chuyển tồn sang kho cách ly.</td></tr>
                    ) : (data.movements || []).map((m) => (
                      <tr key={m.id}><td>{fmtDT(m.at)}</td><td className="mono">{m.movementType}</td><td className="mono">{m.warehouseCode} / {m.binCode}</td><td className="right tnum">{fmtNum(m.qty)}</td><td>{m.note}</td></tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </>
          )}
        </div>
      )}
    </div>
  );
}
