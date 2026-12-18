const urlInput = document.getElementById("urlInput");
const analyzeForm = document.getElementById("analyzeForm");
const analyzeBtn = document.getElementById("analyzeBtn");
const quickDownloadBtn = document.getElementById("quickDownloadBtn");
const errorBox = document.getElementById("errorBox");

const toolsBanner = document.getElementById("toolsBanner");
const toolsDot = document.getElementById("toolsDot");
const toolsMessage = document.getElementById("toolsMessage");
const installToolsBtn = document.getElementById("installToolsBtn");

const previewCard = document.getElementById("previewCard");
const previewThumb = document.getElementById("previewThumb");
const previewPlatform = document.getElementById("previewPlatform");
const previewDuration = document.getElementById("previewDuration");
const previewTitle = document.getElementById("previewTitle");
const previewUploader = document.getElementById("previewUploader");
const qualitySelect = document.getElementById("qualitySelect");
const startDownloadBtn = document.getElementById("startDownloadBtn");

const jobsList = document.getElementById("jobsList");
const jobsCount = document.getElementById("jobsCount");

let currentVideoUrl = null;
let pollTimer = null;

function showError(message) {
    errorBox.textContent = message;
    errorBox.classList.remove("hidden");
}

function clearError() {
    errorBox.textContent = "";
    errorBox.classList.add("hidden");
}

function formatDuration(seconds) {
    if (!seconds || seconds <= 0) return "";
    const total = Math.floor(seconds);
    const hrs = Math.floor(total / 3600);
    const mins = Math.floor((total % 3600) / 60);
    const secs = total % 60;
    if (hrs > 0) {
        return `${hrs}:${String(mins).padStart(2, "0")}:${String(secs).padStart(2, "0")}`;
    }
    return `${mins}:${String(secs).padStart(2, "0")}`;
}

function formatBytes(bytes) {
    if (!bytes || bytes <= 0) return "";
    const units = ["B", "KB", "MB", "GB"];
    let i = 0;
    let size = bytes;
    while (size >= 1024 && i < units.length - 1) {
        size /= 1024;
        i++;
    }
    return `${size.toFixed(1)} ${units[i]}`;
}

function translateState(state) {
    switch (state) {
        case "Queued": return "Đang chờ lượt...";
        case "PreparingTools": return "Đang tải công cụ yt-dlp / FFmpeg...";
        case "Downloading": return "Đang tải video...";
        case "Processing": return "Đang ghép video & âm thanh (.mp4)...";
        case "Completed": return "Hoàn tất";
        case "Cancelled": return "Đã hủy";
        case "Failed": return "Thất bại";
        default: return state;
    }
}

function getPlatformBadgeClass(platform) {
    if (platform === "YouTube") return "badge yt";
    if (platform === "TikTok") return "badge tt";
    return "badge";
}

async function checkToolsStatus() {
    try {
        const res = await fetch("/api/tools/status");
        if (!res.ok) return;
        const data = await res.json();

        toolsBanner.classList.remove("hidden");
        toolsMessage.textContent = data.message;

        if (data.ytDlpReady && data.ffmpegReady) {
            toolsDot.classList.add("ready");
            installToolsBtn.classList.add("hidden");
        } else {
            toolsDot.classList.remove("ready");
            installToolsBtn.classList.remove("hidden");
            installToolsBtn.disabled = data.isInstalling;
            installToolsBtn.textContent = data.isInstalling ? "Đang tải..." : "Cài đặt tự động";
        }
    } catch {
        // Ignore transient errors
    }
}

installToolsBtn.addEventListener("click", async () => {
    clearError();
    installToolsBtn.disabled = true;
    installToolsBtn.textContent = "Đang tải yt-dlp & FFmpeg...";
    toolsMessage.textContent = "Đang tải yt-dlp và FFmpeg (lần đầu mất khoảng 15–30 giây)...";

    try {
        const res = await fetch("/api/tools/install", { method: "POST" });
        const data = await res.json();
        if (!res.ok) {
            throw new Error(data.detail || data.error || "Không thể cài đặt công cụ.");
        }
        await checkToolsStatus();
    } catch (err) {
        showError(err.message);
        await checkToolsStatus();
    }
});

analyzeForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearError();

    const url = urlInput.value.trim();
    if (!url) return;

    analyzeBtn.disabled = true;
    analyzeBtn.textContent = "Đang phân tích...";
    previewCard.classList.add("hidden");

    try {
        const res = await fetch("/api/video/info", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ url })
        });
        const data = await res.json();
        if (!res.ok) {
            throw new Error(data.error || data.detail || "Không thể phân tích video.");
        }

        currentVideoUrl = data.url;
        previewThumb.src = data.thumbnail || "";
        previewThumb.style.display = data.thumbnail ? "block" : "none";
        previewPlatform.textContent = data.platform;
        previewPlatform.className = getPlatformBadgeClass(data.platform);
        previewDuration.textContent = data.durationSeconds ? `Thời lượng: ${formatDuration(data.durationSeconds)}` : "";
        previewTitle.textContent = data.title;
        previewUploader.textContent = `Kênh / Tác giả: ${data.uploader}`;

        qualitySelect.innerHTML = "";
        for (const q of data.qualities) {
            const opt = document.createElement("option");
            opt.value = q.id;
            opt.textContent = `${q.label} — ${q.description}`;
            qualitySelect.appendChild(opt);
        }

        previewCard.classList.remove("hidden");
        await checkToolsStatus();
    } catch (err) {
        showError(err.message);
    } finally {
        analyzeBtn.disabled = false;
        analyzeBtn.textContent = "Phân tích video";
    }
});

async function startDownload(url, qualityId) {
    clearError();
    if (!url) {
        showError("Vui lòng nhập đường dẫn video cần tải.");
        return;
    }

    try {
        const res = await fetch("/api/downloads", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ url, qualityId })
        });
        const data = await res.json();
        if (!res.ok) {
            throw new Error(data.error || data.detail || "Không thể bắt đầu tải xuống.");
        }
        await refreshJobs();
        ensurePolling();
    } catch (err) {
        showError(err.message);
    }
}

startDownloadBtn.addEventListener("click", () => {
    const url = currentVideoUrl || urlInput.value.trim();
    startDownload(url, qualitySelect.value || "best");
});

quickDownloadBtn.addEventListener("click", () => {
    const url = urlInput.value.trim();
    startDownload(url, "best");
});

async function cancelJob(jobId) {
    clearError();
    try {
        const res = await fetch(`/api/downloads/${encodeURIComponent(jobId)}/cancel`, { method: "POST" });
        if (!res.ok && res.status !== 409) {
            const data = await res.json().catch(() => ({}));
            throw new Error(data.error || "Không thể hủy tác vụ.");
        }
        await refreshJobs();
    } catch (err) {
        showError(err.message);
    }
}

async function deleteJob(jobId) {
    await fetch(`/api/downloads/${encodeURIComponent(jobId)}`, { method: "DELETE" });
    await refreshJobs();
}

function escapeHtml(text) {
    const div = document.createElement("div");
    div.textContent = text ?? "";
    return div.innerHTML;
}

async function refreshJobs() {
    try {
        const res = await fetch("/api/downloads");
        if (!res.ok) return;
        const jobs = await res.json();

        jobsCount.textContent = `${jobs.length} tác vụ`;

        if (jobs.length === 0) {
            jobsList.innerHTML = `<p class="empty-state">Chưa có video nào được tải. Dán đường dẫn video từ bất kỳ website nào ở trên để bắt đầu.</p>`;
            return;
        }

        let hasActive = false;

        jobsList.innerHTML = jobs.map(job => {
            const isActive = !["Completed", "Failed", "Cancelled"].includes(job.state);
            if (isActive) hasActive = true;

            const statusParts = [
                job.platform,
                job.qualityId.toUpperCase(),
                translateState(job.state)
            ];
            if (job.downloadSpeed) statusParts.push(job.downloadSpeed);
            if (job.eta) statusParts.push(`Còn ${job.eta}`);
            if (job.fileSizeBytes) statusParts.push(formatBytes(job.fileSizeBytes));

            const downloadButton = job.state === "Completed"
                ? `<a class="btn btn-accent btn-sm" href="/api/downloads/${encodeURIComponent(job.jobId)}/file" download>Lưu về máy</a>`
                : "";

            const cancelButton = isActive
                ? `<button class="btn btn-warn btn-sm" type="button" onclick="cancelJob('${escapeHtml(job.jobId)}')">Hủy</button>`
                : "";

            const errorHtml = job.error
                ? `<div class="alert-error" style="margin-top:4px;">${escapeHtml(job.error)}</div>`
                : "";

            return `
                <div class="job-item">
                    <div class="job-top">
                        <div>
                            <div class="job-title">${escapeHtml(job.title || job.url)}</div>
                            <div class="job-sub">${escapeHtml(statusParts.join(" • "))}</div>
                        </div>
                        <div class="job-actions">
                            ${downloadButton}
                            ${cancelButton}
                            <button class="btn btn-danger btn-sm" type="button" onclick="deleteJob('${escapeHtml(job.jobId)}')">Xóa</button>
                        </div>
                    </div>
                    <div class="progress-track">
                        <div class="progress-fill" style="width: ${Math.min(100, Math.max(0, job.progress || 0))}%"></div>
                    </div>
                    ${errorHtml}
                </div>
            `;
        }).join("");

        if (!hasActive && pollTimer) {
            clearInterval(pollTimer);
            pollTimer = null;
            checkToolsStatus();
        }
    } catch {
        // Ignore transient network errors
    }
}

function ensurePolling() {
    if (!pollTimer) {
        pollTimer = setInterval(refreshJobs, 1200);
    }
}

checkToolsStatus();
refreshJobs();
