// ===========================================
// FierWaller Monitor - Logs Page JavaScript
// ===========================================

let currentPage = 1;
let pageSize = 50;
let autoRefreshInterval = null;
let totalLogs = 0;

document.addEventListener('DOMContentLoaded', function() {
    initializeControls();
    loadLogs();
    
    // Auto refresh
    if (document.getElementById('autoRefresh')?.checked) {
        startAutoRefresh();
    }
});

function initializeControls() {
    // Filter controls
    document.getElementById('btnApplyFilter')?.addEventListener('click', function() {
        currentPage = 1;
        loadLogs();
    });

    // Enter key on filter inputs
    ['filterMethod', 'filterStatus', 'filterUrl'].forEach(id => {
        document.getElementById(id)?.addEventListener('keypress', function(e) {
            if (e.key === 'Enter') {
                currentPage = 1;
                loadLogs();
            }
        });
    });

    // Auto refresh toggle
    document.getElementById('autoRefresh')?.addEventListener('change', function() {
        if (this.checked) {
            startAutoRefresh();
        } else {
            stopAutoRefresh();
        }
    });

    // Select all checkbox
    document.getElementById('selectAll')?.addEventListener('change', function() {
        document.querySelectorAll('#logsTableBody input[type="checkbox"]').forEach(cb => {
            cb.checked = this.checked;
        });
        updateDeleteButton();
    });

    // Delete selected
    document.getElementById('btnDeleteSelected')?.addEventListener('click', function() {
        // Note: This would need a backend endpoint to delete specific logs
        FierWaller.showToast('هذه الميزة قيد التطوير', 'info');
    });
}

async function loadLogs() {
    const loading = document.getElementById('loadingState');
    const empty = document.getElementById('emptyLogsState');
    const tableBody = document.getElementById('logsTableBody');
    
    loading?.classList.remove('d-none');
    empty?.classList.add('d-none');
    
    try {
        const method = document.getElementById('filterMethod')?.value || '';
        const status = document.getElementById('filterStatus')?.value || '';
        const url = document.getElementById('filterUrl')?.value || '';
        
        let queryParams = `?skip=${(currentPage - 1) * pageSize}&take=${pageSize}`;
        if (method) queryParams += `&method=${method}`;
        if (status) queryParams += `&statusCode=${status}`;
        if (url) queryParams += `&host=${encodeURIComponent(url)}`;

        const result = await FierWaller.api.get(`/api/proxy/logs${queryParams}`);
        
        totalLogs = result.total;
        document.getElementById('logsCount').textContent = `${totalLogs} سجل`;

        if (result.data.length === 0) {
            tableBody.innerHTML = '';
            empty?.classList.remove('d-none');
        } else {
            renderLogs(result.data);
            renderPagination();
        }
    } catch (error) {
        FierWaller.showToast('فشل تحميل السجلات: ' + error.message, 'error');
    } finally {
        loading?.classList.add('d-none');
    }
}

function renderLogs(logs) {
    const tableBody = document.getElementById('logsTableBody');
    if (!tableBody) return;

    tableBody.innerHTML = logs.map((log, index) => {
        const url = new URL(log.url);
        return `
            <tr data-id="${log.id}">
                <td><input type="checkbox" class="form-check-input log-checkbox" value="${log.id}" onchange="updateDeleteButton()"></td>
                <td>${(currentPage - 1) * pageSize + index + 1}</td>
                <td>${FierWaller.formatDate(log.timestamp)}</td>
                <td><span class="method-badge ${log.method.toLowerCase()}">${log.method}</span></td>
                <td>${log.host}</td>
                <td class="url-cell" title="${url.pathname}">${url.pathname}</td>
                <td><span class="status-badge ${log.statusColor}">${log.statusCode || '-'}</span></td>
                <td>${FierWaller.formatBytes((log.requestSize || 0) + (log.responseSize || 0))}</td>
                <td>${log.duration ? log.duration.toFixed(0) + ' ms' : '-'}</td>
                <td>
                    <button class="btn btn-sm btn-outline-primary" onclick="showRequestDetails('${log.id}')">
                        <i class="bi bi-eye"></i>
                    </button>
                </td>
            </tr>
        `;
    }).join('');

    // Reset select all
    document.getElementById('selectAll').checked = false;
}

function renderPagination() {
    const pagination = document.getElementById('pagination');
    if (!pagination) return;

    const totalPages = Math.ceil(totalLogs / pageSize);
    let html = '';

    // Previous button
    html += `
        <li class="page-item ${currentPage === 1 ? 'disabled' : ''}">
            <a class="page-link" href="#" onclick="goToPage(${currentPage - 1}); return false;">السابق</a>
        </li>
    `;

    // Page numbers
    const startPage = Math.max(1, currentPage - 2);
    const endPage = Math.min(totalPages, currentPage + 2);

    if (startPage > 1) {
        html += `<li class="page-item"><a class="page-link" href="#" onclick="goToPage(1); return false;">1</a></li>`;
        if (startPage > 2) {
            html += `<li class="page-item disabled"><span class="page-link">...</span></li>`;
        }
    }

    for (let i = startPage; i <= endPage; i++) {
        html += `
            <li class="page-item ${i === currentPage ? 'active' : ''}">
                <a class="page-link" href="#" onclick="goToPage(${i}); return false;">${i}</a>
            </li>
        `;
    }

    if (endPage < totalPages) {
        if (endPage < totalPages - 1) {
            html += `<li class="page-item disabled"><span class="page-link">...</span></li>`;
        }
        html += `<li class="page-item"><a class="page-link" href="#" onclick="goToPage(${totalPages}); return false;">${totalPages}</a></li>`;
    }

    // Next button
    html += `
        <li class="page-item ${currentPage === totalPages || totalPages === 0 ? 'disabled' : ''}">
            <a class="page-link" href="#" onclick="goToPage(${currentPage + 1}); return false;">التالي</a>
        </li>
    `;

    pagination.innerHTML = html;
}

function goToPage(page) {
    const totalPages = Math.ceil(totalLogs / pageSize);
    if (page < 1 || page > totalPages) return;
    currentPage = page;
    loadLogs();
}

function updateDeleteButton() {
    const selected = document.querySelectorAll('#logsTableBody input[type="checkbox"]:checked').length;
    const btn = document.getElementById('btnDeleteSelected');
    if (btn) {
        btn.disabled = selected === 0;
        btn.innerHTML = `<i class="bi bi-trash me-1"></i> حذف المحدد (${selected})`;
    }
}

function startAutoRefresh() {
    autoRefreshInterval = setInterval(loadLogs, 5000);
}

function stopAutoRefresh() {
    if (autoRefreshInterval) {
        clearInterval(autoRefreshInterval);
        autoRefreshInterval = null;
    }
}

async function showRequestDetails(id) {
    try {
        const data = await FierWaller.api.get(`/api/proxy/logs/${id}`);
        
        // General info
        const generalInfo = document.getElementById('generalInfo');
        if (generalInfo) {
            generalInfo.innerHTML = `
                <div class="detail-item">
                    <div class="detail-label">الرابط</div>
                    <div class="detail-value">${data.url}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">النوع</div>
                    <div class="detail-value"><span class="method-badge ${data.method.toLowerCase()}">${data.method}</span></div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">الحالة</div>
                    <div class="detail-value">${data.statusCode} ${data.statusDescription || ''}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">المضيف</div>
                    <div class="detail-value">${data.host}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">البروتوكول</div>
                    <div class="detail-value">${data.isHttps ? 'HTTPS' : 'HTTP'} ${data.protocol || ''}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">المدة</div>
                    <div class="detail-value">${data.duration ? data.duration.toFixed(2) + ' ms' : '-'}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">حجم الطلب</div>
                    <div class="detail-value">${FierWaller.formatBytes(data.requestSize || 0)}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">حجم الرد</div>
                    <div class="detail-value">${FierWaller.formatBytes(data.responseSize || 0)}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">نوع المحتوى</div>
                    <div class="detail-value">${data.contentType || '-'}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">الوقت</div>
                    <div class="detail-value">${FierWaller.formatDate(data.timestamp)}</div>
                </div>
            `;
        }

        // Request headers
        document.getElementById('requestHeaders').textContent = formatHeaders(data.requestHeaders);
        
        // Response headers
        document.getElementById('responseHeaders').textContent = formatHeaders(data.responseHeaders);
        
        // Request body
        document.getElementById('requestBody').textContent = formatBody(data.requestBody);
        
        // Response body
        document.getElementById('responseBody').textContent = formatBody(data.responseBody);

        // Store data for copy
        window.currentRequestData = data;

        // Show modal
        const modal = new bootstrap.Modal(document.getElementById('requestModal'));
        modal.show();
    } catch (error) {
        FierWaller.showToast('فشل تحميل تفاصيل الطلب', 'error');
    }
}

function formatHeaders(headers) {
    if (!headers || Object.keys(headers).length === 0) {
        return 'لا توجد رؤوس';
    }
    return Object.entries(headers).map(([key, value]) => `${key}: ${value}`).join('\n');
}

function formatBody(body) {
    if (!body) return 'لا يوجد محتوى';
    
    try {
        const parsed = JSON.parse(body);
        return JSON.stringify(parsed, null, 2);
    } catch {
        return body;
    }
}

// Copy details button
document.getElementById('btnCopyDetails')?.addEventListener('click', function() {
    if (window.currentRequestData) {
        const text = JSON.stringify(window.currentRequestData, null, 2);
        navigator.clipboard.writeText(text).then(() => {
            FierWaller.showToast('تم نسخ التفاصيل', 'success');
        });
    }
});

// Cleanup on page unload
window.addEventListener('beforeunload', stopAutoRefresh);