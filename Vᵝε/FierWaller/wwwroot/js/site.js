// ===========================================
// FierWaller Monitor - Main Site JavaScript
// ===========================================

// Global utility functions
const FierWaller = {
    // Toast notification helper
    showToast: function(message, type = 'info') {
        const toastContainer = document.getElementById('toastContainer');
        if (!toastContainer) return;

        const toastId = 'toast-' + Date.now();
        const iconMap = {
            'success': 'bi-check-circle-fill',
            'error': 'bi-x-circle-fill',
            'warning': 'bi-exclamation-triangle-fill',
            'info': 'bi-info-circle-fill'
        };

        const toastHtml = `
            <div id="${toastId}" class="toast toast-${type}" role="alert" aria-live="assertive" aria-atomic="true">
                <div class="toast-body d-flex align-items-center">
                    <i class="bi ${iconMap[type] || iconMap.info} me-2"></i>
                    <span>${message}</span>
                    <button type="button" class="btn-close btn-close-white ms-auto" data-bs-dismiss="toast"></button>
                </div>
            </div>
        `;

        toastContainer.insertAdjacentHTML('beforeend', toastHtml);
        const toastElement = document.getElementById(toastId);
        const toast = new bootstrap.Toast(toastElement, { delay: 4000 });
        toast.show();

        toastElement.addEventListener('hidden.bs.toast', () => {
            toastElement.remove();
        });
    },

    // Format bytes to human readable
    formatBytes: function(bytes) {
        if (bytes === 0) return '0 B';
        const sizes = ['B', 'KB', 'MB', 'GB'];
        const i = Math.floor(Math.log(bytes) / Math.log(1024));
        return (bytes / Math.pow(1024, i)).toFixed(2) + ' ' + sizes[i];
    },

    // Format date to Arabic locale
    formatDate: function(dateString) {
        const date = new Date(dateString);
        return date.toLocaleString('ar-SA', {
            year: 'numeric',
            month: '2-digit',
            day: '2-digit',
            hour: '2-digit',
            minute: '2-digit',
            second: '2-digit'
        });
    },

    // Format time only
    formatTime: function(dateString) {
        const date = new Date(dateString);
        return date.toLocaleTimeString('ar-SA');
    },

    // Truncate URL for display
    truncateUrl: function(url, maxLength = 60) {
        if (!url) return '';
        return url.length > maxLength ? url.substring(0, maxLength) + '...' : url;
    },

    // API helper
    api: {
        get: async function(url) {
            const response = await fetch(url);
            if (!response.ok) throw new Error(`HTTP error! status: ${response.status}`);
            return response.json();
        },
        post: async function(url, data = null) {
            const response = await fetch(url, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: data ? JSON.stringify(data) : null
            });
            if (!response.ok) throw new Error(`HTTP error! status: ${response.status}`);
            return response.json();
        },
        put: async function(url, data) {
            const response = await fetch(url, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(data)
            });
            if (!response.ok) throw new Error(`HTTP error! status: ${response.status}`);
            return response.json();
        },
        delete: async function(url) {
            const response = await fetch(url, { method: 'DELETE' });
            if (!response.ok) throw new Error(`HTTP error! status: ${response.status}`);
            return response.json();
        }
    },

    // Update sidebar status
    updateSidebarStatus: function(isRunning) {
        const statusIndicator = document.getElementById('sidebarStatus');
        if (statusIndicator) {
            const dot = statusIndicator.querySelector('.status-dot');
            const text = statusIndicator.querySelector('.status-text');
            
            if (isRunning) {
                dot.classList.remove('offline');
                dot.classList.add('online');
                text.textContent = 'Proxy نشط';
            } else {
                dot.classList.remove('online');
                dot.classList.add('offline');
                text.textContent = 'Proxy متوقف';
            }
        }
    },

    // Update connection status badge
    updateConnectionStatus: function(isConnected) {
        const statusBadge = document.getElementById('connectionStatus');
        if (statusBadge) {
            statusBadge.innerHTML = isConnected 
                ? '<span class="badge bg-success"><i class="bi bi-circle-fill me-1"></i>متصل</span>'
                : '<span class="badge bg-secondary"><i class="bi bi-circle-fill me-1"></i>غير متصل</span>';
        }
    }
};

// Sidebar toggle for mobile
document.addEventListener('DOMContentLoaded', function() {
    const sidebarToggle = document.getElementById('sidebarToggle');
    const sidebar = document.querySelector('.sidebar');

    if (sidebarToggle && sidebar) {
        sidebarToggle.addEventListener('click', function() {
            sidebar.classList.toggle('show');
        });

        // Close sidebar when clicking outside on mobile
        document.addEventListener('click', function(event) {
            if (window.innerWidth < 992) {
                if (!sidebar.contains(event.target) && !sidebarToggle.contains(event.target)) {
                    sidebar.classList.remove('show');
                }
            }
        });
    }

    // Initial status check
    checkProxyStatus();
});

// Check proxy status on page load
async function checkProxyStatus() {
    try {
        const status = await FierWaller.api.get('/api/proxy/status');
        FierWaller.updateSidebarStatus(status.isRunning);
        FierWaller.updateConnectionStatus(true);
    } catch (error) {
        console.error('Failed to check proxy status:', error);
        FierWaller.updateConnectionStatus(false);
    }
}
