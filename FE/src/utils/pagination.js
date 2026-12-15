// Publish a collection only after every page belongs to the same result set.
export async function readAllPages(loadPage, idField) {
  const rows = [];
  const seen = new Set();
  let count, pages;
  for (let page = 1; ; page++) {
    const result = await loadPage(page);
    const { items, totalCount, totalPages } = result ?? {};
    if (!Array.isArray(items) || result.page !== page ||
        !Number.isSafeInteger(totalCount) || totalCount < 0 ||
        !Number.isSafeInteger(totalPages) || totalPages < 0 ||
        (page > 1 && (count !== totalCount || pages !== totalPages)) ||
        (totalCount > 0 && (!items.length || totalPages < page))) {
      throw new Error('Dữ liệu phân trang thiếu hoặc đã thay đổi. Vui lòng tải lại.');
    }
    count = totalCount;
    pages = totalPages;
    for (const row of items) {
      const id = row[idField] ?? row.id;
      if (id != null && seen.has(id)) throw new Error('Bản ghi bị trùng giữa các trang. Vui lòng tải lại.');
      if (id != null) seen.add(id);
      rows.push(row);
    }
    if (page >= pages) {
      if (rows.length !== count) throw new Error('Chưa tải đủ dữ liệu.');
      return rows;
    }
  }
}
