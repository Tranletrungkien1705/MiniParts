import React, { useEffect, useState } from 'react';
import { api, exportCurrentTable, fmtMoney, fmtNum } from '../api';
import { PaginationBar, SvgHorizontalBarChart, usePagination, rd } from '../components/UiComponents';

const VI_STATUS = {
  Normal: ['Bình thường', 'success'],
  Warning: ['Cảnh báo công nợ', 'warning'],
  Blocked: ['Khóa tín dụng', 'danger'],
  Active: ['Đang hoạt động', 'success'],
  Suspended: ['Tạm ngưng', 'danger'],
};

const VI_SUPPLIER_TYPE = {
  OEM: 'Hãng chính hãng',
  Aftermarket: 'Phụ tùng thay thế',
  Distributor: 'Nhà phân phối',
  Local: 'Nhà cung cấp nội địa',
};

function viStatusLabel(code) {
  return VI_STATUS[code]?.[0] || code || '—';
}

function ViStatusBadge({ status }) {
  const [label, cls] = VI_STATUS[status] || [status || '—', 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
}

// ===== R4: BÁO CÁO NHẬP - XUẤT - TỒN THÔNG TƯ 200 MẪU S10/S11-DN =====
export function ReportNxtTt200Page({ setSubbarActions, onOpenPart, flash }) {
  const [data, setData] = useState(null);
  const [whFilter, setWhFilter] = useState('');
  const [days, setDays] = useState(30);

  async function load() {
    try {
      const res = await api(`/api/v1/reports/nxt-tt200?warehouse=${encodeURIComponent(whFilter)}&days=${days}`);
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [whFilter, days]);

  useEffect(() => {
    if (!data) return;
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Bao cao Nhap Xuat Ton Thong tu 200',
              ['Mã phụ tùng', 'Tên phụ tùng', 'Kho', 'Giá vốn bình quân', 'SL đầu kỳ', 'Giá trị đầu kỳ', 'SL nhập', 'Giá trị nhập', 'SL xuất', 'Giá trị xuất', 'SL cuối kỳ', 'Giá trị cuối kỳ'],
              (data.items || []).map((r) => [r.sku, r.name, r.warehouseCode, r.costPrice, r.openQty, r.openValue, r.qtyIn, r.inValue, r.qtyOut, r.outValue, r.closeQty, r.closeValue])
            )
          }
        >
          Xuất Excel sổ Nhập - Xuất - Tồn
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'SO TONG HOP NHAP - XUAT - TON KHO (THONG TU 200 S10/S11-DN)',
              ['Mã phụ tùng', 'Tên phụ tùng', 'Đầu kỳ', 'Nhập', 'Xuất', 'Cuối kỳ', 'Giá trị cuối kỳ'],
              (data.items || []).map((r) => [r.sku, r.name, r.openQty, `+${r.qtyIn}`, `-${r.qtyOut}`, r.closeQty, fmtMoney(r.closeValue)])
            )
          }
        >
          In PDF sổ Nhập - Xuất - Tồn
        </button>
      </>
    );
  }, [data]);

  const pag = usePagination(data?.items || [], 15);
  if (!data) return <div className="card muted">Đang tổng hợp sổ Nhập - Xuất - Tồn Thông tư 200...</div>;

  return (
    <>
      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 220 }}>
          <label>Kho</label>
          <select value={whFilter} onChange={(e) => setWhFilter(e.target.value)}>
            <option value="">Tất cả kho</option>
            <option value="KHO-PT01">KHO-PT01</option>
            <option value="KHO-PT02">KHO-PT02</option>
            <option value="KHO-PT03">KHO-PT03</option>
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 200 }}>
          <label>Kỳ đối chiếu</label>
          <select value={days} onChange={(e) => setDays(Number(e.target.value))}>
            <option value={7}>7 ngày gần nhất</option>
            <option value={30}>30 ngày gần nhất</option>
            <option value={90}>90 ngày (Quý)</option>
          </select>
        </div>
      </div>

      <div className="kpi-grid">
        <div className="kpi"><div className="kpi-label">Giá trị đầu kỳ</div><div className="kpi-val">{fmtMoney(data.totalOpenValue)}</div></div>
        <div className="kpi"><div className="kpi-label">Tổng nhập trong kỳ</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>+{fmtMoney(data.totalInValue)}</div></div>
        <div className="kpi"><div className="kpi-label">Tổng xuất trong kỳ</div><div className="kpi-val" style={{ color: 'var(--warn)' }}>-{fmtMoney(data.totalOutValue)}</div></div>
        <div className="kpi"><div className="kpi-label">Giá trị cuối kỳ (Bình quân)</div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtMoney(data.totalCloseValue)}</div></div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã phụ tùng</th>
                <th>Tên phụ tùng</th>
                <th>Kho</th>
                <th className="right">Giá vốn bình quân</th>
                <th className="right">Đầu kỳ</th>
                <th className="right">Nhập (+)</th>
                <th className="right">Xuất (-)</th>
                <th className="right">Cuối kỳ</th>
                <th className="right">Giá trị cuối kỳ</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((r) => (
                <tr key={r.sku} {...rd(r, () => onOpenPart(r.sku))}>
                  <td className="mono"><b>{r.sku}</b></td>
                  <td>{r.name}</td>
                  <td className="mono">{r.warehouseCode}</td>
                  <td className="right tnum">{fmtMoney(r.costPrice)}</td>
                  <td className="right tnum">{fmtNum(r.openQty)}</td>
                  <td className="right tnum" style={{ color: 'var(--ok)' }}>+{fmtNum(r.qtyIn)}</td>
                  <td className="right tnum" style={{ color: 'var(--warn)' }}>-{fmtNum(r.qtyOut)}</td>
                  <td className="right tnum"><b>{fmtNum(r.closeQty)}</b></td>
                  <td className="right tnum"><b>{fmtMoney(r.closeValue)}</b></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}

// ===== R5: DOANH THU BÁN SỈ ĐẠI LÝ & CÔNG NỢ PHẢI THU =====
export function ReportB2BArPage({ setSubbarActions, flash }) {
  const [data, setData] = useState(null);

  async function load() {
    try {
      setData(await api('/api/v1/reports/b2b-ar'));
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, []);

  useEffect(() => {
    if (!data) return;
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Bao cao Doanh thu va Cong no phai thu Dai ly',
              ['Mã đại lý', 'Tên đại lý', 'Hạng đại lý', 'Doanh thu đơn', 'Nợ hiện tại', 'Hạn mức', 'Tỷ lệ sử dụng (%)', 'Tuổi nợ', 'Trạng thái tín dụng'],
              (data.items || []).map((d) => [d.dealerCode, d.name, d.dealerTier, d.revenue, d.currentDebt, d.creditLimit, d.utilizationPct, d.agingBucket, viStatusLabel(d.creditStatus)])
            )
          }
        >
          Xuất Excel công nợ đại lý
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'BAO CAO DOANH THU & CONG NO PHAI THU DAI LY',
              ['Mã đại lý', 'Tên đại lý', 'Doanh thu', 'Nợ hiện tại', 'Hạn mức', 'Tuổi nợ', 'Trạng thái'],
              (data.items || []).map((d) => [d.dealerCode, d.name, fmtMoney(d.revenue), fmtMoney(d.currentDebt), fmtMoney(d.creditLimit), d.agingBucket, viStatusLabel(d.creditStatus)])
            )
          }
        >
          In PDF công nợ đại lý
        </button>
      </>
    );
  }, [data]);

  const pag = usePagination(data?.items || [], 15);
  if (!data) return <div className="card muted">Đang phân tích doanh thu và công nợ phải thu đại lý...</div>;

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-label">Doanh thu thuần bán sỉ (sau trả hàng)</div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtMoney(data.totalNetRevenue)}</div>
          <div className="kpi-sub">Đã trừ giá trị hàng trả lại: {fmtMoney(data.totalReturnsRefund)}</div>
        </div>
        <div className="kpi"><div className="kpi-label">Tổng công nợ phải thu đại lý</div><div className="kpi-val">{fmtMoney(data.totalArDebt)}</div></div>
        <div className="kpi"><div className="kpi-label">Số ngày thu tiền bình quân</div><div className="kpi-val">{data.dsoDays} ngày</div></div>
        <div className="kpi"><div className="kpi-label">Đại lý đang khóa tín dụng</div><div className="kpi-val" style={{ color: 'var(--err)' }}>{data.blockedDealers} đại lý</div></div>
      </div>

      <div className="card">
        <div className="card-header"><h3 className="card-title">So sánh công nợ phải thu theo đại lý</h3></div>
        <SvgHorizontalBarChart
          data={(data.items || []).map((d) => ({
            label: `${d.dealerCode} — ${d.name} (${d.agingBucket})`,
            value: d.currentDebt,
            color: d.creditStatus === 'Blocked' ? '#dc2626' : d.creditStatus === 'Warning' ? '#d97706' : '#047857',
          }))}
          formatVal={(v) => fmtMoney(v)}
        />
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã đại lý</th>
                <th>Tên đại lý</th>
                <th>Hạng</th>
                <th className="right">Doanh thu bán sỉ</th>
                <th className="right">Nợ hiện tại / Hạn mức</th>
                <th className="right">Sử dụng hạn mức</th>
                <th>Tuổi công nợ</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((d) => (
                <tr key={d.dealerCode} {...rd(d)}>
                  <td className="mono"><b>{d.dealerCode}</b></td>
                  <td>{d.name}</td>
                  <td><span className="badge info">{d.dealerTier}</span></td>
                  <td className="right tnum">{fmtMoney(d.revenue)}</td>
                  <td className="right tnum"><b>{fmtMoney(d.currentDebt)}</b> / {fmtMoney(d.creditLimit)}</td>
                  <td className="right tnum">{d.utilizationPct}%</td>
                  <td>{d.agingBucket}</td>
                  <td><ViStatusBadge status={d.creditStatus} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}

// ===== R6: TỶ LỆ GIAO ĐỦ ĐÚNG HẠN NHÀ CUNG CẤP, THU HỒI XÁC CŨ & HAO HỤT KIỂM KÊ =====
export function ReportVendorWorkshopPage({ setSubbarActions, flash }) {
  const [data, setData] = useState(null);

  async function load() {
    try {
      setData(await api('/api/v1/reports/vendor-workshop'));
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, []);

  useEffect(() => {
    if (!data) return;
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Hieu suat Nha cung cap va Thu hoi xac cu',
              ['Mã nhà cung cấp', 'Tên nhà cung cấp', 'Loại', 'Thời gian giao hàng (ngày)', 'Tỷ lệ giao đủ đúng hạn (%)', 'Điểm đánh giá', 'Trạng thái'],
              (data.suppliers || []).map((s) => [s.code, s.name, VI_SUPPLIER_TYPE[s.supplierType] || s.supplierType, s.leadTimeDays, s.onTimeRate, s.ratingScore, viStatusLabel(s.status)])
            )
          }
        >
          Xuất Excel nhà cung cấp &amp; xưởng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'BAO CAO HIEU SUAT NHA CUNG CAP, THU HOI XAC CU & HAO HUT KIEM KE',
              ['Mã NCC', 'Tên nhà cung cấp', 'Loại', 'Thời gian giao', 'Giao đủ đúng hạn', 'Điểm'],
              (data.suppliers || []).map((s) => [s.code, s.name, VI_SUPPLIER_TYPE[s.supplierType] || s.supplierType, `${s.leadTimeDays} ngày`, `${s.onTimeRate}%`, s.ratingScore])
            )
          }
        >
          In PDF nhà cung cấp &amp; xưởng
        </button>
      </>
    );
  }, [data]);

  const pag = usePagination(data?.suppliers || [], 15);
  if (!data) return <div className="card muted">Đang tổng hợp tỷ lệ giao đủ đúng hạn của nhà cung cấp và tỷ lệ thu hồi xác cũ...</div>;

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-label">Tỷ lệ giao đủ đúng hạn bình quân</div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{data.avgVendorOtifPct}%</div>
          <div className="kpi-sub">Tỷ lệ lỗi kiểm tra đầu vào: {data.iqcDefectPct}% · Phiếu lệch đối khớp 3 chiều: {data.grn3WayBlockedCount}</div>
        </div>
        <div className="kpi">
          <div className="kpi-label">Tỷ lệ thu hồi xác phụ tùng cũ</div>
          <div className="kpi-val" style={{ color: 'var(--ok)' }}>{data.coreRecoveryRatePct}%</div>
          <div className="kpi-sub">Tỷ lệ kỹ thuật viên trả phụ tùng thừa: {data.workshopReturnRatePct}%</div>
        </div>
        <div className="kpi">
          <div className="kpi-label">Tổng hao hụt kiểm kê đã duyệt</div>
          <div className="kpi-val" style={{ color: 'var(--warn)' }}>{fmtMoney(data.totalCycleShrinkageValue)}</div>
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="card-header" style={{ padding: '14px 18px' }}><h3 className="card-title">Bảng điểm hiệu suất nhà cung cấp</h3></div>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã nhà cung cấp</th>
                <th>Tên nhà cung cấp</th>
                <th>Loại</th>
                <th className="right">Thời gian giao hàng</th>
                <th className="right">Tỷ lệ giao đủ đúng hạn</th>
                <th className="right">Đánh giá</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((s) => (
                <tr key={s.id} {...rd(s)}>
                  <td className="mono"><b>{s.code}</b></td>
                  <td>{s.name}</td>
                  <td><span className="badge primary">{VI_SUPPLIER_TYPE[s.supplierType] || s.supplierType}</span></td>
                  <td className="right tnum">{s.leadTimeDays} ngày</td>
                  <td className="right tnum"><b>{s.onTimeRate}%</b></td>
                  <td className="right tnum">★ {s.ratingScore}</td>
                  <td><ViStatusBadge status={s.status} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}
