namespace Picasa.AwA.App;

internal static class AppStyles
{
    public const string Css = """
        .picasa-app {
            --app-bg: #0b0d10;
            --app-bg-elevated: #111419;
            --app-panel: #0e1115;
            --app-surface: #0f1216;
            --app-surface-raised: #15181e;
            --app-surface-muted: #1b2028;
            --app-text: #eef1f6;
            --app-text-strong: #f7f9fc;
            --app-text-2: #c4ccd9;
            --app-text-muted: #7f8999;
            --app-text-dim: #667080;
            --app-border: rgba(255, 255, 255, 0.07);
            --app-border-soft: rgba(255, 255, 255, 0.05);
            --app-hover: rgba(255, 255, 255, 0.07);
            --app-hover-strong: rgba(255, 255, 255, 0.12);
            --app-input-bg: rgba(255, 255, 255, 0.06);
            --app-chip-bg: rgba(255, 255, 255, 0.055);
            --app-chip-text: #c4ccd9;
            --app-accent: #4f8df7;
            --app-accent-hover: #659dfb;
            --app-accent-soft: rgba(79, 141, 247, 0.16);
            --app-accent-text: #c5dcff;
            --app-accent-text-soft: #9dc0ff;
            --app-selection-bg: rgba(79, 141, 247, 0.17);
            --app-tile-bg: #15181e;
            --app-tile-border: rgba(255, 255, 255, 0.055);
            --app-tile-selected-bg: #181e29;
            --app-tile-placeholder: #14171c;
            --app-tile-placeholder-icon: #566173;
            --app-tile-selected-border: #5f9cff;
            --app-tile-caption: #b2bbca;
            --app-tile-selected-caption: #e2edff;
            --app-badge-bg: rgba(8, 10, 14, 0.78);
            --app-badge-text: #d7e3f7;
            --app-badge-hdr-bg: rgba(78, 52, 120, 0.86);
            --app-badge-hdr-text: #e5d5ff;
            --app-badge-error-bg: rgba(110, 34, 44, 0.88);
            --app-badge-error-text: #ffc9d0;
            --app-filmstrip-bg: #0d0f13;
            --app-status-bg: #0b0d10;
            --app-overlay-bg: rgba(13, 16, 21, 0.8);
            --app-overlay-strong: rgba(17, 20, 26, 0.9);
            --app-overlay-text: #dce4f0;
            --app-nav-bg: rgba(16, 19, 24, 0.55);
            --app-nav-hover: rgba(36, 43, 55, 0.9);
            --app-nav-text: rgba(255, 255, 255, 0.78);
            --app-sheet-bg: #151920;
            --app-sheet-border: rgba(255, 255, 255, 0.09);
            --app-pill-bg: rgba(31, 37, 48, 0.9);
            --app-pill-text: #d9e2ef;
            --app-pill-accent-bg: rgba(79, 141, 247, 0.24);
            --app-pill-accent-text: #c7ddff;
            --app-pill-hdr-bg: rgba(100, 70, 160, 0.55);
            --app-pill-hdr-text: #eadbff;
            --app-toast-bg: rgba(27, 33, 44, 0.96);
            --app-toast-border: rgba(255, 255, 255, 0.1);
            --app-toast-text: #edf2fa;
            --app-danger-bg: rgba(239, 91, 108, 0.15);
            --app-danger-hover: rgba(239, 91, 108, 0.24);
            --app-danger-text: #ff9aa7;
            --app-danger-icon-bg: rgba(239, 91, 108, 0.14);
            --app-danger-icon: #ff8c9b;
            --app-danger-text-strong: #f6f8fb;
            --app-placeholder-bg: #12161c;
            --app-scroll-thumb: rgba(255, 255, 255, 0.18);
        }

        .picasa-app.theme-light {
            --app-bg: #f1f3f6;
            --app-bg-elevated: #ffffff;
            --app-panel: #f7f8fa;
            --app-surface: #f7f8fa;
            --app-surface-raised: #ffffff;
            --app-surface-muted: #e9edf3;
            --app-text: #1b2230;
            --app-text-strong: #10151f;
            --app-text-2: #3e4858;
            --app-text-muted: #697487;
            --app-text-dim: #7c8697;
            --app-border: rgba(15, 23, 42, 0.11);
            --app-border-soft: rgba(15, 23, 42, 0.07);
            --app-hover: rgba(15, 23, 42, 0.06);
            --app-hover-strong: rgba(15, 23, 42, 0.1);
            --app-input-bg: rgba(15, 23, 42, 0.055);
            --app-chip-bg: rgba(15, 23, 42, 0.06);
            --app-chip-text: #3e4858;
            --app-accent: #2f6fe4;
            --app-accent-hover: #3f7ef2;
            --app-accent-soft: rgba(47, 111, 228, 0.12);
            --app-accent-text: #1f57c3;
            --app-accent-text-soft: #2f6fe4;
            --app-selection-bg: rgba(47, 111, 228, 0.12);
            --app-tile-bg: #ffffff;
            --app-tile-border: rgba(15, 23, 42, 0.08);
            --app-tile-selected-bg: #e8f0ff;
            --app-tile-placeholder: #eef1f6;
            --app-tile-placeholder-icon: #9aa5b6;
            --app-tile-selected-border: #2f6fe4;
            --app-tile-caption: #4d596b;
            --app-tile-selected-caption: #1f3f7a;
            --app-badge-bg: rgba(255, 255, 255, 0.9);
            --app-badge-text: #263247;
            --app-badge-hdr-bg: rgba(105, 72, 176, 0.9);
            --app-badge-hdr-text: #ffffff;
            --app-badge-error-bg: rgba(193, 53, 69, 0.92);
            --app-badge-error-text: #ffffff;
            --app-filmstrip-bg: #f4f6f9;
            --app-status-bg: #eef1f5;
            --app-overlay-bg: rgba(255, 255, 255, 0.92);
            --app-overlay-strong: rgba(255, 255, 255, 0.96);
            --app-overlay-text: #1b2230;
            --app-nav-bg: rgba(255, 255, 255, 0.76);
            --app-nav-hover: rgba(255, 255, 255, 0.98);
            --app-nav-text: #263247;
            --app-sheet-bg: #ffffff;
            --app-sheet-border: rgba(15, 23, 42, 0.12);
            --app-pill-bg: rgba(255, 255, 255, 0.92);
            --app-pill-text: #263247;
            --app-pill-accent-bg: rgba(47, 111, 228, 0.12);
            --app-pill-accent-text: #1f57c3;
            --app-pill-hdr-bg: rgba(105, 72, 176, 0.14);
            --app-pill-hdr-text: #5b3aa0;
            --app-toast-bg: rgba(27, 33, 44, 0.95);
            --app-toast-border: rgba(255, 255, 255, 0.12);
            --app-toast-text: #f2f5fa;
            --app-danger-bg: rgba(220, 56, 72, 0.1);
            --app-danger-hover: rgba(220, 56, 72, 0.18);
            --app-danger-text: #b42335;
            --app-danger-icon-bg: rgba(220, 56, 72, 0.1);
            --app-danger-icon: #c03544;
            --app-danger-text-strong: #10151f;
            --app-placeholder-bg: #e9edf3;
            --app-scroll-thumb: rgba(15, 23, 42, 0.22);
        }

        .picasa-app {
            width: 100%;
            height: 100%;
            display: flex;
            flex-direction: column;
            overflow: hidden;
            background-color: var(--app-bg);
            color: var(--app-text);
            padding-top: env(safe-area-inset-top, 0px);
            padding-bottom: env(safe-area-inset-bottom, 0px);
            padding-left: env(safe-area-inset-left, 0px);
            padding-right: env(safe-area-inset-right, 0px);
        }

        .topbar {
            height: 58px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            gap: 10px;
            padding-left: 16px;
            padding-right: 10px;
            background-color: var(--app-bg-elevated);
            border-bottom: 1px solid var(--app-border);
        }

        .brand {
            display: flex;
            align-items: center;
            gap: 10px;
            flex-shrink: 0;
        }

        .brand-mark {
            width: 34px;
            height: 34px;
            border-radius: 10px;
            background: linear-gradient(135deg, #4f8df7 0%, #7b5cf5 100%);
            display: flex;
            align-items: center;
            justify-content: center;
            color: #ffffff;
            box-shadow: 0 4px 14px rgba(79, 141, 247, 0.28);
            flex-shrink: 0;
        }

        .brand-text {
            display: flex;
            flex-direction: column;
            gap: 1px;
        }

        .brand-title {
            font-size: 15px;
            font-weight: 700;
            letter-spacing: 0.2px;
            color: var(--app-text-strong);
            white-space: nowrap;
        }

        .brand-subtitle {
            font-size: 11px;
            color: var(--app-text-muted);
            white-space: nowrap;
        }

        .topbar-spacer {
            flex: 1;
            min-width: 4px;
        }

        .topbar-group {
            display: flex;
            align-items: center;
            gap: 6px;
            flex-shrink: 0;
        }

        .mobile-only {
            display: none;
        }

        .icon-btn {
            width: 36px;
            height: 36px;
            border-radius: 10px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            justify-content: center;
            color: var(--app-text-muted);
            cursor: pointer;
            transition: background-color 140ms ease, color 140ms ease;
        }

        .icon-btn:hover {
            background-color: var(--app-hover);
            color: var(--app-text-strong);
        }

        .icon-btn.active {
            background-color: var(--app-accent-soft);
            color: var(--app-accent-text-soft);
        }

        .icon-btn.favorited {
            color: #ff6b81;
            background-color: rgba(255, 107, 129, 0.13);
        }

        .icon-btn.small {
            width: 30px;
            height: 30px;
            border-radius: 8px;
        }

        .icon-btn.disabled {
            opacity: 0.32;
        }

        .icon-btn.mobile-only {
            display: none;
        }

        .btn {
            height: 36px;
            padding-left: 14px;
            padding-right: 14px;
            border-radius: 10px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            justify-content: center;
            gap: 7px;
            font-size: 13px;
            font-weight: 600;
            cursor: pointer;
            white-space: nowrap;
            transition: background-color 140ms ease, color 140ms ease;
        }

        .btn.soft {
            background-color: var(--app-chip-bg);
            color: var(--app-text);
        }

        .btn.soft:hover {
            background-color: var(--app-hover-strong);
            color: var(--app-text-strong);
        }

        .btn.ghost {
            color: var(--app-text-2);
            background-color: transparent;
        }

        .btn.ghost:hover {
            background-color: var(--app-hover);
            color: var(--app-text-strong);
        }

        .btn.accent {
            background-color: var(--app-accent);
            color: #ffffff;
            box-shadow: 0 4px 14px rgba(79, 141, 247, 0.25);
        }

        .btn.accent:hover {
            background-color: var(--app-accent-hover);
        }

        .btn.danger {
            background-color: var(--app-danger-bg);
            color: var(--app-danger-text);
        }

        .btn.danger:hover {
            background-color: var(--app-danger-hover);
        }

        .btn.small {
            height: 32px;
            padding-left: 11px;
            padding-right: 11px;
            border-radius: 9px;
            font-size: 12px;
            gap: 6px;
        }

        .chip-btn {
            height: 32px;
            padding-left: 10px;
            padding-right: 11px;
            border-radius: 9px;
            display: flex;
            align-items: center;
            gap: 6px;
            background-color: var(--app-chip-bg);
            color: var(--app-chip-text);
            font-size: 12px;
            font-weight: 600;
            cursor: pointer;
            white-space: nowrap;
            flex-shrink: 0;
            transition: background-color 140ms ease, color 140ms ease;
        }

        .chip-btn:hover {
            background-color: var(--app-hover-strong);
            color: var(--app-text-strong);
        }

        .search-box {
            height: 36px;
            width: 250px;
            min-width: 0;
            padding-left: 11px;
            padding-right: 11px;
            border-radius: 10px;
            display: flex;
            align-items: center;
            gap: 8px;
            background-color: var(--app-input-bg);
            border: 1px solid var(--app-border-soft);
            color: var(--app-text-muted);
        }

        .search-input {
            flex: 1;
            min-width: 0;
            height: 32px;
            padding: 0;
            border: 0;
            outline: none;
            background-color: transparent;
            color: var(--app-text-strong);
            font-size: 13px;
        }

        .search-input::placeholder {
            color: var(--app-text-muted);
        }

        /* ------------------------------------------------ custom title bar controls */

        .window-controls {
            display: flex;
            align-items: center;
            gap: 2px;
            flex-shrink: 0;
            align-self: stretch;
            padding-top: 4px;
            margin-left: 4px;
        }

        .caption-btn {
            width: 40px;
            height: 32px;
            border-radius: 7px;
            display: flex;
            align-items: center;
            justify-content: center;
            color: var(--app-text-muted);
            cursor: pointer;
            flex-shrink: 0;
            transition: background-color 120ms ease, color 120ms ease;
        }

        .caption-btn:hover {
            background-color: var(--app-hover);
            color: var(--app-text-strong);
        }

        .caption-btn.close:hover {
            background-color: #d13438;
            color: #ffffff;
        }

        /* ------------------------------------------------ library view */

        .library-root {
            flex: 1;
            min-height: 0;
            display: flex;
            position: relative;
            background-color: var(--app-bg);
            animation: app-fade-in 160ms ease-out;
        }

        .sidebar {
            width: 238px;
            flex-shrink: 0;
            display: flex;
            flex-direction: column;
            gap: 4px;
            padding: 12px 10px 14px 10px;
            background-color: var(--app-panel);
            border-right: 1px solid var(--app-border);
            overflow-y: auto;
        }

        .sidebar-scrim {
            display: none;
        }

        .sidebar-title {
            padding: 10px 10px 4px 10px;
            font-size: 11px;
            font-weight: 700;
            letter-spacing: 1.1px;
            color: var(--app-text-muted);
        }

        .side-item {
            height: 38px;
            padding-left: 10px;
            padding-right: 10px;
            border-radius: 9px;
            display: flex;
            align-items: center;
            gap: 10px;
            color: var(--app-text-2);
            font-size: 13px;
            font-weight: 500;
            cursor: pointer;
            flex-shrink: 0;
            transition: background-color 120ms ease, color 120ms ease;
        }

        .side-item:hover {
            background-color: var(--app-hover);
            color: var(--app-text-strong);
        }

        .side-item.active {
            background-color: var(--app-accent-soft);
            color: var(--app-accent-text);
        }

        .side-item-label {
            flex: 1;
            min-width: 0;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .side-count {
            font-size: 11px;
            color: var(--app-text-muted);
            flex-shrink: 0;
        }

        .side-divider {
            height: 1px;
            margin-top: 6px;
            margin-bottom: 6px;
            background-color: var(--app-border-soft);
            flex-shrink: 0;
        }

        .sidebar-footer {
            margin-top: auto;
            padding-top: 12px;
            display: flex;
            flex-direction: column;
            gap: 8px;
        }

        .sidebar-open-btn {
            height: 38px;
            padding-left: 12px;
            padding-right: 12px;
            border-radius: 10px;
            display: flex;
            align-items: center;
            justify-content: flex-start;
            gap: 8px;
            background-color: var(--app-accent-soft);
            color: var(--app-accent-text);
            font-size: 13px;
            font-weight: 600;
            cursor: pointer;
        }

        .sidebar-open-btn:hover {
            background-color: var(--app-selection-bg);
        }

        .sidebar-file-btn {
            width: 100%;
            justify-content: flex-start;
            padding-left: 12px;
            padding-right: 12px;
            gap: 8px;
            height: 36px;
            font-size: 13px;
        }

        .sidebar-hint {
            padding-left: 6px;
            padding-right: 6px;
            font-size: 11px;
            color: var(--app-text-dim);
        }

        .library-main {
            flex: 1;
            min-width: 0;
            min-height: 0;
            display: flex;
            flex-direction: column;
            position: relative;
        }

        .library-subbar {
            height: 52px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            gap: 10px;
            padding-left: 20px;
            padding-right: 18px;
            background-color: var(--app-surface);
            border-bottom: 1px solid var(--app-border-soft);
        }

        .library-heading {
            font-size: 15px;
            font-weight: 650;
            color: var(--app-text-strong);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
            flex-shrink: 1;
        }

        .library-meta {
            font-size: 12px;
            color: var(--app-text-muted);
            white-space: nowrap;
            flex-shrink: 0;
        }

        .grid-scroll {
            flex: 1;
            min-height: 0;
            overflow-y: auto;
            overflow-x: hidden;
            background-color: var(--app-bg);
        }

        .grid-content {
            position: relative;
            width: 100%;
        }

        .grid-group-title {
            position: absolute;
            left: 20px;
            height: 36px;
            display: flex;
            align-items: center;
            gap: 8px;
            color: var(--app-text);
            font-size: 13px;
            font-weight: 650;
            white-space: nowrap;
        }

        .grid-group-count {
            color: var(--app-text-muted);
            font-size: 11px;
            font-weight: 500;
        }

        .grid-row {
            position: absolute;
            display: flex;
            align-items: flex-start;
            gap: 14px;
        }

        .grid-search-empty {
            flex: 1;
            display: flex;
            flex-direction: column;
            align-items: center;
            justify-content: center;
            gap: 8px;
            color: var(--app-text-muted);
            padding: 80px 40px;
            text-align: center;
        }

        .tile {
            display: flex;
            flex-direction: column;
            padding: 6px;
            border-radius: 12px;
            cursor: pointer;
            flex-shrink: 0;
            transition: background-color 120ms ease;
        }

        .tile:hover {
            background-color: var(--app-hover);
        }

        .tile.selected {
            background-color: var(--app-selection-bg);
        }

        .tile-frame {
            background-color: var(--app-tile-bg);
            border: 1px solid var(--app-tile-border);
            border-radius: 9px;
            overflow: hidden;
            display: flex;
            align-items: center;
            justify-content: center;
            position: relative;
            flex-shrink: 0;
        }

        .tile.selected .tile-frame {
            border-color: var(--app-tile-selected-border);
            background-color: var(--app-tile-selected-bg);
        }

        .tile-image {
            width: 100%;
            height: 100%;
            object-fit: contain;
            animation: app-fade-in 200ms ease-out;
        }

        .tile-placeholder {
            width: 100%;
            height: 100%;
            display: flex;
            align-items: center;
            justify-content: center;
            color: var(--app-tile-placeholder-icon);
            background-color: var(--app-tile-placeholder);
        }

        .tile-placeholder.error {
            color: var(--app-danger-icon);
        }

        .tile-badge {
            position: absolute;
            top: 6px;
            right: 6px;
            height: 20px;
            padding-left: 7px;
            padding-right: 7px;
            border-radius: 6px;
            background-color: var(--app-badge-bg);
            color: var(--app-badge-text);
            font-size: 10px;
            font-weight: 650;
            display: flex;
            align-items: center;
            white-space: nowrap;
        }

        .tile-badge.hdr {
            background-color: var(--app-badge-hdr-bg);
            color: var(--app-badge-hdr-text);
        }

        .tile-badge.error {
            background-color: var(--app-badge-error-bg);
            color: var(--app-badge-error-text);
        }

        .tile-caption {
            height: 28px;
            padding-top: 6px;
            padding-left: 3px;
            padding-right: 3px;
            font-size: 12px;
            color: var(--app-tile-caption);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
            flex-shrink: 0;
        }

        .tile.selected .tile-caption {
            color: var(--app-tile-selected-caption);
        }

        .selection-bar {
            height: 54px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            gap: 10px;
            padding-left: 20px;
            padding-right: 16px;
            background-color: var(--app-placeholder-bg);
            border-top: 1px solid var(--app-border);
        }

        .selection-name {
            flex: 1;
            min-width: 0;
            font-size: 13px;
            color: var(--app-text);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .empty-state {
            flex: 1;
            min-height: 0;
            display: flex;
            flex-direction: column;
            align-items: center;
            justify-content: center;
            gap: 12px;
            padding: 32px;
            text-align: center;
            background-color: var(--app-bg);
        }

        .empty-mark {
            width: 72px;
            height: 72px;
            border-radius: 22px;
            background-color: var(--app-accent-soft);
            color: var(--app-accent-text-soft);
            display: flex;
            align-items: center;
            justify-content: center;
            margin-bottom: 4px;
        }

        .empty-title {
            font-size: 21px;
            font-weight: 700;
            color: var(--app-text-strong);
        }

        .empty-desc {
            font-size: 13px;
            color: var(--app-text-muted);
            max-width: 420px;
            line-height: 1.5;
        }

        .empty-actions {
            display: flex;
            align-items: center;
            justify-content: center;
            gap: 10px;
            margin-top: 8px;
            flex-wrap: wrap;
        }

        .empty-hint {
            margin-top: 10px;
            font-size: 12px;
            color: var(--app-text-dim);
            max-width: 460px;
            line-height: 1.5;
        }

        /* ------------------------------------------------ viewer */

        .viewer-topbar .file-title-wrap {
            flex: 1;
            min-width: 0;
            display: flex;
            flex-direction: column;
            gap: 1px;
        }

        .file-title {
            font-size: 14px;
            font-weight: 650;
            color: var(--app-text-strong);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .file-sub {
            font-size: 11px;
            color: var(--app-text-muted);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .back-btn {
            height: 36px;
            padding-left: 10px;
            padding-right: 12px;
            border-radius: 10px;
            display: flex;
            align-items: center;
            gap: 5px;
            color: var(--app-text-2);
            font-size: 13px;
            font-weight: 600;
            cursor: pointer;
            flex-shrink: 0;
            transition: background-color 140ms ease, color 140ms ease;
        }

        .back-btn:hover {
            background-color: var(--app-hover);
            color: var(--app-text-strong);
        }

        .zoom-chip {
            height: 32px;
            min-width: 66px;
            padding-left: 8px;
            padding-right: 8px;
            border-radius: 8px;
            display: flex;
            align-items: center;
            justify-content: center;
            color: var(--app-text);
            font-size: 12px;
            font-weight: 650;
            white-space: nowrap;
            cursor: pointer;
            background-color: var(--app-chip-bg);
        }

        .zoom-chip:hover {
            background-color: var(--app-hover-strong);
        }

        .viewer-body {
            flex: 1;
            min-height: 0;
            display: flex;
            flex-direction: column;
            background-color: var(--app-bg);
            position: relative;
            animation: app-fade-in 160ms ease-out;
        }

        .viewer-main {
            flex: 1;
            min-height: 0;
            display: flex;
            position: relative;
            overflow: hidden;
        }

        .stage {
            flex: 1;
            min-width: 0;
            min-height: 0;
            position: relative;
            background-color: var(--app-bg);
            overflow: hidden;
        }

        .stage-surface {
            width: 100%;
            height: 100%;
            display: block;
            cursor: grab;
        }

        .stage-nav {
            position: absolute;
            top: 50%;
            width: 44px;
            height: 72px;
            margin-top: -36px;
            border-radius: 12px;
            display: flex;
            align-items: center;
            justify-content: center;
            color: var(--app-nav-text);
            background-color: var(--app-nav-bg);
            cursor: pointer;
            transition: background-color 140ms ease, color 140ms ease;
        }

        .stage-nav:hover {
            background-color: var(--app-nav-hover);
            color: var(--app-text-strong);
        }

        .stage-nav.left {
            left: 12px;
        }

        .stage-nav.right {
            right: 12px;
        }

        .stage-loading {
            position: absolute;
            left: 50%;
            bottom: 20px;
            transform: translateX(-50%);
            height: 34px;
            padding-left: 12px;
            padding-right: 14px;
            border-radius: 17px;
            display: flex;
            align-items: center;
            gap: 8px;
            background-color: var(--app-overlay-strong);
            border: 1px solid var(--app-sheet-border);
            color: var(--app-overlay-text);
            font-size: 12px;
            font-weight: 550;
            white-space: nowrap;
            pointer-events: none;
            animation: app-fade-in 160ms ease-out;
        }

        .stage-error-card {
            position: absolute;
            left: 50%;
            top: 50%;
            transform: translateX(-50%) translateY(-50%);
            width: 420px;
            max-width: 86%;
            padding: 22px;
            border-radius: 16px;
            display: flex;
            flex-direction: column;
            align-items: center;
            gap: 8px;
            text-align: center;
            background-color: var(--app-sheet-bg);
            border: 1px solid var(--app-sheet-border);
            box-shadow: 0 20px 50px rgba(0, 0, 0, 0.28);
            animation: app-pop-in 180ms ease-out;
        }

        .stage-error-icon {
            width: 46px;
            height: 46px;
            border-radius: 14px;
            background-color: var(--app-danger-icon-bg);
            color: var(--app-danger-icon);
            display: flex;
            align-items: center;
            justify-content: center;
            margin-bottom: 2px;
        }

        .stage-error-title {
            font-size: 15px;
            font-weight: 700;
            color: var(--app-danger-text-strong);
        }

        .stage-error-msg {
            font-size: 12px;
            color: var(--app-text-muted);
            line-height: 1.5;
            word-break: break-word;
        }

        .stage-error-actions {
            margin-top: 8px;
            display: flex;
            gap: 8px;
        }

        .stage-note {
            position: absolute;
            left: 14px;
            bottom: 14px;
            max-width: 58%;
            padding: 6px 10px;
            border-radius: 8px;
            background-color: var(--app-overlay-bg);
            color: var(--app-overlay-text);
            font-size: 11px;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
            pointer-events: none;
        }

        .stage-badges {
            position: absolute;
            left: 14px;
            top: 14px;
            display: flex;
            align-items: center;
            gap: 6px;
            pointer-events: none;
        }

        .stage-pill {
            height: 26px;
            padding-left: 9px;
            padding-right: 9px;
            border-radius: 8px;
            background-color: var(--app-pill-bg);
            color: var(--app-pill-text);
            font-size: 11px;
            font-weight: 600;
            display: flex;
            align-items: center;
            gap: 5px;
            white-space: nowrap;
        }

        .stage-pill.accent {
            background-color: var(--app-pill-accent-bg);
            color: var(--app-pill-accent-text);
        }

        .stage-pill.hdr {
            background-color: var(--app-pill-hdr-bg);
            color: var(--app-pill-hdr-text);
        }

        .frame-pager {
            position: absolute;
            left: 50%;
            bottom: 14px;
            transform: translateX(-50%);
            height: 34px;
            padding-left: 4px;
            padding-right: 4px;
            border-radius: 17px;
            display: flex;
            align-items: center;
            gap: 4px;
            background-color: var(--app-overlay-strong);
            border: 1px solid var(--app-sheet-border);
            color: var(--app-overlay-text);
            font-size: 12px;
            font-weight: 600;
            white-space: nowrap;
            box-shadow: 0 8px 22px rgba(0, 0, 0, 0.22);
        }

        .pager-btn {
            width: 28px;
            height: 26px;
            border-radius: 13px;
            display: flex;
            align-items: center;
            justify-content: center;
            color: var(--app-overlay-text);
            cursor: pointer;
        }

        .pager-btn:hover {
            background-color: var(--app-hover);
            color: var(--app-text-strong);
        }

        .pager-btn.disabled {
            opacity: 0.3;
        }

        .pager-label {
            padding-left: 6px;
            padding-right: 6px;
        }

        .info-panel {
            width: 328px;
            flex-shrink: 0;
            display: flex;
            flex-direction: column;
            background-color: var(--app-panel);
            border-left: 1px solid var(--app-border);
            overflow: hidden;
            z-index: 20;
            animation: app-info-in 190ms ease-out;
        }

        .info-header {
            height: 48px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            padding-left: 16px;
            padding-right: 8px;
            gap: 8px;
            border-bottom: 1px solid var(--app-border-soft);
        }

        .info-title {
            flex: 1;
            font-size: 13px;
            font-weight: 700;
            color: var(--app-text-strong);
        }

        .info-scroll {
            flex: 1;
            min-height: 0;
            overflow-y: auto;
            padding: 12px 16px 24px 16px;
            display: flex;
            flex-direction: column;
            gap: 14px;
        }

        .info-section {
            display: flex;
            flex-direction: column;
            gap: 8px;
            padding-bottom: 12px;
            border-bottom: 1px solid var(--app-border-soft);
        }

        .info-section-title {
            font-size: 11px;
            font-weight: 700;
            letter-spacing: 0.8px;
            color: var(--app-text-muted);
        }

        .info-row {
            display: flex;
            align-items: flex-start;
            gap: 10px;
            font-size: 12px;
            line-height: 1.45;
        }

        .info-label {
            width: 76px;
            flex-shrink: 0;
            color: var(--app-text-muted);
        }

        .info-value {
            flex: 1;
            min-width: 0;
            color: var(--app-text);
            word-break: break-word;
        }

        .info-badge-row {
            display: flex;
            align-items: center;
            gap: 6px;
            flex-wrap: wrap;
            padding-top: 2px;
        }

        .info-empty {
            font-size: 12px;
            color: var(--app-text-muted);
            padding-top: 8px;
        }

        .info-hint {
            font-size: 11px;
            color: var(--app-text-muted);
            line-height: 1.5;
        }

        .filmstrip {
            height: 126px;
            flex-shrink: 0;
            background-color: var(--app-filmstrip-bg);
            border-top: 1px solid var(--app-border);
            position: relative;
        }

        .filmstrip-canvas {
            width: 100%;
            height: 100%;
            display: block;
            cursor: grab;
        }

        .viewer-status {
            height: 28px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            gap: 10px;
            padding-left: 14px;
            padding-right: 14px;
            background-color: var(--app-status-bg);
            border-top: 1px solid var(--app-border-soft);
            font-size: 11px;
            color: var(--app-text-muted);
            white-space: nowrap;
            overflow: hidden;
        }

        .status-file {
            color: var(--app-text);
            font-weight: 600;
            overflow: hidden;
            text-overflow: ellipsis;
            flex-shrink: 1;
            min-width: 0;
        }

        .status-meta {
            flex-shrink: 0;
        }

        .status-spacer {
            flex: 1;
        }

        .status-accent {
            color: var(--app-accent-text-soft);
            flex-shrink: 0;
        }

        .toast-layer {
            position: absolute;
            left: 0;
            right: 0;
            bottom: 88px;
            display: flex;
            justify-content: center;
            pointer-events: none;
            z-index: 60;
        }

        .toast {
            max-width: 80%;
            padding: 10px 16px;
            border-radius: 12px;
            background-color: var(--app-toast-bg);
            border: 1px solid var(--app-toast-border);
            color: var(--app-toast-text);
            font-size: 12px;
            font-weight: 550;
            box-shadow: 0 10px 30px rgba(0, 0, 0, 0.35);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
            animation: app-slide-up 180ms ease-out;
        }

        /* ------------------------------------------------ context menu / drop / slideshow */

        .context-menu-backdrop {
            position: fixed;
            left: 0;
            top: 0;
            width: 100%;
            height: 100%;
            background-color: rgba(0, 0, 0, 0.001);
            z-index: 70;
            animation: app-fade-in 120ms ease-out;
        }

        .context-menu {
            position: fixed;
            z-index: 80;
            min-width: 216px;
            max-width: calc(100vw - 16px);
            max-height: calc(100vh - 16px);
            overflow-y: auto;
            padding: 6px;
            border-radius: 12px;
            display: flex;
            flex-direction: column;
            gap: 1px;
            background-color: var(--app-surface-raised);
            border: 1px solid var(--app-sheet-border);
            box-shadow: 0 18px 44px rgba(0, 0, 0, 0.38);
            color: var(--app-text);
            animation: app-menu-in 160ms ease-out;
        }

        .ctx-item {
            height: 34px;
            padding-left: 10px;
            padding-right: 10px;
            border-radius: 8px;
            display: flex;
            align-items: center;
            gap: 9px;
            font-size: 13px;
            font-weight: 500;
            color: var(--app-text);
            cursor: pointer;
            white-space: nowrap;
            flex-shrink: 0;
            transition: background-color 110ms ease, color 110ms ease;
        }

        .ctx-item:hover,
        .ctx-item:focus {
            background-color: var(--app-hover-strong);
            color: var(--app-text-strong);
        }

        .ctx-item.danger {
            color: var(--app-danger-text);
        }

        .ctx-item.danger:hover,
        .ctx-item.danger:focus {
            background-color: var(--app-danger-hover);
            color: var(--app-danger-text);
        }

        .ctx-item.disabled {
            opacity: 0.4;
            pointer-events: none;
        }

        .ctx-icon {
            width: 18px;
            height: 18px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            justify-content: center;
            color: var(--app-text-muted);
        }

        .ctx-item.danger .ctx-icon {
            color: var(--app-danger-icon);
        }

        .ctx-label {
            flex: 1;
            min-width: 0;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .ctx-shortcut {
            padding-left: 16px;
            font-size: 11px;
            color: var(--app-text-muted);
            flex-shrink: 0;
        }

        .ctx-sep {
            height: 1px;
            margin-top: 4px;
            margin-bottom: 4px;
            margin-left: 6px;
            margin-right: 6px;
            background-color: var(--app-border-soft);
            flex-shrink: 0;
        }

        .drop-overlay {
            position: fixed;
            left: 0;
            top: 0;
            width: 100%;
            height: 100%;
            z-index: 65;
            display: flex;
            align-items: center;
            justify-content: center;
            background-color: rgba(8, 11, 16, 0.58);
            pointer-events: none;
            animation: app-fade-in 140ms ease-out;
        }

        .drop-card {
            padding: 28px 38px;
            border-radius: 20px;
            border: 2px dashed var(--app-accent);
            background-color: var(--app-sheet-bg);
            box-shadow: 0 24px 60px rgba(0, 0, 0, 0.42);
            display: flex;
            flex-direction: column;
            align-items: center;
            gap: 8px;
            color: var(--app-text-strong);
            text-align: center;
            animation: app-pop-in 180ms ease-out;
        }

        .drop-icon {
            width: 60px;
            height: 60px;
            border-radius: 18px;
            background-color: var(--app-accent-soft);
            color: var(--app-accent-text-soft);
            display: flex;
            align-items: center;
            justify-content: center;
            margin-bottom: 4px;
        }

        .drop-title {
            font-size: 17px;
            font-weight: 700;
            color: var(--app-text-strong);
        }

        .drop-desc {
            font-size: 12px;
            color: var(--app-text-muted);
        }

        .slideshow-overlay {
            position: absolute;
            left: 0;
            right: 0;
            bottom: 18px;
            z-index: 30;
            display: flex;
            justify-content: center;
            pointer-events: none;
        }

        .slideshow-bar {
            pointer-events: auto;
            height: 48px;
            padding-left: 12px;
            padding-right: 8px;
            border-radius: 24px;
            display: flex;
            align-items: center;
            gap: 6px;
            background-color: var(--app-overlay-strong);
            border: 1px solid var(--app-sheet-border);
            box-shadow: 0 12px 34px rgba(0, 0, 0, 0.38);
            color: var(--app-overlay-text);
            animation: app-slide-up 200ms ease-out;
        }

        .slideshow-info {
            max-width: 210px;
            padding-left: 4px;
            padding-right: 8px;
            display: flex;
            flex-direction: column;
            gap: 1px;
            min-width: 0;
        }

        .slideshow-count {
            font-size: 12px;
            font-weight: 650;
            color: var(--app-text-strong);
            white-space: nowrap;
        }

        .slideshow-name {
            font-size: 10px;
            color: var(--app-text-muted);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .slideshow-btn {
            width: 32px;
            height: 32px;
            border-radius: 10px;
        }

        .slideshow-bar .chip-btn {
            height: 30px;
            border-radius: 10px;
            padding-left: 9px;
            padding-right: 10px;
        }

        .slideshow-exit {
            color: var(--app-danger-text);
        }

        /* ------------------------------------------------ responsive */

        @media (max-width: 900px) {
            .search-box {
                width: 190px;
            }

            .brand-subtitle {
                display: none;
            }

            .info-panel {
                position: absolute;
                right: 0;
                top: 0;
                bottom: 0;
                width: 320px;
                max-width: 86%;
                box-shadow: -18px 0 40px rgba(0, 0, 0, 0.3);
            }

            .filmstrip {
                height: 108px;
            }
        }

        @media (max-width: 720px) {
            .topbar {
                height: 52px;
                padding-left: 10px;
                padding-right: 8px;
                gap: 6px;
            }

            .mobile-only,
            .icon-btn.mobile-only {
                display: flex;
            }

            .desktop-only {
                display: none;
            }

            .window-controls {
                display: none;
            }

            .brand-text {
                display: none;
            }

            .brand-mark {
                width: 32px;
                height: 32px;
            }

            .search-box {
                flex: 1;
                width: auto;
                min-width: 0;
                height: 34px;
            }

            .sidebar {
                position: absolute;
                left: 0;
                top: 0;
                bottom: 0;
                width: 284px;
                max-width: 84%;
                z-index: 40;
                transform: translateX(-106%);
                transition: transform 200ms ease;
                box-shadow: 18px 0 40px rgba(0, 0, 0, 0.3);
            }

            .sidebar.open {
                transform: translateX(0);
                animation: app-sidebar-in 220ms ease-out;
            }

            .sidebar-scrim {
                display: block;
                position: absolute;
                left: 0;
                right: 0;
                top: 0;
                bottom: 0;
                background-color: rgba(0, 0, 0, 0.42);
                z-index: 35;
                animation: app-fade-in 180ms ease-out;
            }

            .library-subbar {
                height: 48px;
                padding-left: 14px;
                padding-right: 10px;
                gap: 8px;
            }

            .library-heading {
                font-size: 14px;
            }

            .selection-bar {
                height: 56px;
                padding-left: 14px;
                padding-right: 10px;
            }

            .viewer-topbar .back-label {
                display: none;
            }

            .back-btn {
                padding-left: 8px;
                padding-right: 8px;
            }

            .zoom-group .zoom-step {
                display: none;
            }

            .filmstrip {
                height: 92px;
            }

            .stage-nav {
                width: 36px;
                height: 58px;
                margin-top: -29px;
                border-radius: 10px;
            }

            .stage-nav.left {
                left: 6px;
            }

            .stage-nav.right {
                right: 6px;
            }

            .stage-note {
                display: none;
            }

            .viewer-status {
                height: 26px;
                padding-left: 10px;
                padding-right: 10px;
                gap: 8px;
            }

            .hide-mobile {
                display: none;
            }

            .empty-title {
                font-size: 19px;
            }

            .stage-loading {
                bottom: 12px;
            }

            .toast-layer {
                bottom: 72px;
            }

            .slideshow-overlay {
                bottom: 10px;
            }

            .slideshow-info {
                display: none;
            }
        }

        @media (max-width: 480px) {
            .hide-narrow {
                display: none;
            }

            .file-sub {
                display: none;
            }

            .topbar {
                gap: 3px;
            }

            .topbar .icon-btn {
                width: 32px;
                height: 32px;
            }

            .topbar-group {
                gap: 2px;
            }

            .zoom-chip {
                min-width: 54px;
                padding-left: 5px;
                padding-right: 5px;
                font-size: 11px;
            }

            .chip-btn .chip-text {
                display: none;
            }

            .sidebar {
                width: 262px;
            }

            .grid-group-title {
                left: 14px;
            }

            .stage-pill {
                height: 24px;
                font-size: 10px;
                padding-left: 7px;
                padding-right: 7px;
            }

            .empty-state {
                padding: 22px;
            }

            .settings-nav {
                width: 200px;
                padding: 0 8px 10px 8px;
            }

            .settings-main-head {
                padding-left: 16px;
            }

            .settings-scroll-area {
                padding: 14px;
            }

            .assoc-card {
                width: 100%;
            }

            .qr-overlay {
                padding: 10px;
            }

            .qr-dialog {
                max-height: 88vh;
            }

            .qr-result-head {
                flex-wrap: wrap;
            }
        }

        /* ------------------------------------------------ thin scrollbars */

        .grid-scroll,
        .info-scroll,
        .sidebar,
        .context-menu,
        .settings-nav,
        .settings-scroll-area,
        .qr-dialog-body {
            scrollbar-width: thin;
            scrollbar-color: var(--app-scroll-thumb) transparent;
        }

        /* ------------------------------------------------ settings window (Arc components + layout) */

        .settings-overlay {
            position: fixed;
            left: 0;
            top: 0;
            width: 100%;
            height: 100%;
            z-index: 95;
            background-color: var(--app-bg);
            animation: app-fade-in 160ms ease-out;
        }

        .settings-embedded-root {
            width: 100%;
            height: 100%;
            display: flex;
            flex-direction: column;
            background-color: var(--app-bg);
            color: var(--app-text);
            overflow: hidden;
            position: relative;
        }

        .settings-window-root {
            position: relative;
            width: 100%;
            height: 100%;
            display: flex;
            flex-direction: column;
            background-color: var(--app-bg);
            color: var(--app-text);
            overflow: hidden;
        }

        .settings-titlebar {
            height: 44px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            padding-left: 14px;
            background-color: var(--app-bg-elevated);
            border-bottom: 1px solid var(--app-border-soft);
        }

        .settings-titlebar-mark {
            width: 22px;
            height: 22px;
            border-radius: 4px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            justify-content: center;
            background: linear-gradient(135deg, #4f8df7 0%, #7b5cf5 100%);
            color: #ffffff;
            box-shadow: 0 3px 10px rgba(79, 141, 247, 0.32);
            margin-right: 9px;
        }

        .settings-titlebar-text {
            display: flex;
            align-items: center;
            gap: 6px;
        }

        .settings-titlebar-brand {
            font-size: 12px;
            font-weight: 600;
            color: var(--app-text);
        }

        .settings-titlebar-sub {
            font-size: 11px;
            color: var(--app-text-muted);
        }

        .settings-titlebar .window-controls {
            align-self: stretch;
            padding-top: 4px;
            margin-left: 4px;
        }

        .settings-layout {
            flex: 1;
            min-height: 0;
            display: flex;
            flex-direction: row;
            background-color: var(--app-bg);
            color: var(--app-text);
        }

        .settings-nav {
            width: 240px;
            flex-shrink: 0;
            height: 100%;
            display: flex;
            flex-direction: column;
            gap: 4px;
            padding: 18px 12px 14px 12px;
            background-color: var(--app-panel);
            border-right: 1px solid var(--app-border);
            overflow-y: auto;
        }

        .settings-kicker {
            padding: 2px 10px 8px 10px;
            font-size: 10px;
            font-weight: 700;
            letter-spacing: .12em;
            color: var(--app-text-dim);
        }

        .settings-nav-btn {
            width: 100%;
            height: 44px;
            justify-content: flex-start;
            gap: 9px;
            padding-left: 11px;
            padding-right: 11px;
            border-radius: 6px;
        }

        .settings-nav-btn .settings-nav-label {
            flex: 1;
            min-width: 0;
            text-align: left;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .settings-nav-spacer {
            flex: 1;
        }

        .settings-main {
            flex: 1;
            min-width: 0;
            min-height: 0;
            display: flex;
            flex-direction: column;
            background-color: var(--app-bg);
        }

        .settings-main-head {
            height: 72px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            gap: 12px;
            padding-left: 28px;
            padding-right: 28px;
            border-bottom: 1px solid var(--app-border-soft);
            background-color: var(--app-bg);
        }

        .settings-main-title {
            font-size: 21px;
            font-weight: 700;
            letter-spacing: -.01em;
            color: var(--app-text-strong);
        }

        .settings-scroll-area {
            flex: 1;
            min-height: 0;
            padding: 20px 28px 28px 28px;
        }

        .settings-section {
            width: 100%;
            max-width: 920px;
            margin-left: auto;
            margin-right: auto;
            display: flex;
            flex-direction: column;
            gap: 13px;
        }

        /* ---------- file associations ---------- */

        .assoc-summary {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 15px;
            padding: 15px 18px;
            border-radius: 8px;
            background: linear-gradient(135deg, var(--app-panel) 0%, var(--app-surface) 100%);
            border: 1px solid var(--app-accent-soft);
            box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.04);
        }

        .assoc-ring {
            flex-shrink: 0;
        }

        .assoc-summary-title {
            flex: 1;
            min-width: 0;
            display: flex;
            align-items: baseline;
            gap: 7px;
            color: var(--app-text-strong);
        }

        .assoc-summary-label {
            font-size: 14px;
            font-weight: 650;
            color: var(--app-text-strong);
        }

        .assoc-summary-count {
            font-size: 18px;
            font-weight: 750;
            color: var(--app-accent-text-soft);
        }

        .settings-filter {
            align-self: flex-start;
        }

        .assoc-list {
            padding: 0;
            gap: 0;
            border-radius: 8px;
            overflow: hidden;
            background-color: var(--app-panel);
            border: 1px solid var(--app-border);
        }

        .assoc-rows {
            display: flex;
            flex-direction: column;
        }

        .assoc-row {
            height: 58px;
            padding-left: 15px;
            padding-right: 15px;
            display: flex;
            align-items: center;
            gap: 12px;
            border-bottom: 1px solid var(--app-border-soft);
        }

        .assoc-row.active {
            background: linear-gradient(90deg, var(--app-accent-soft), transparent 55%);
        }

        .assoc-tile {
            width: 38px;
            height: 38px;
            border-radius: 5px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            justify-content: center;
            background-color: var(--app-chip-bg);
            border: 1px solid var(--app-border-soft);
        }

        .assoc-tile-text {
            font-size: 10px;
            font-weight: 800;
            letter-spacing: .02em;
            color: var(--app-text-2);
        }

        .assoc-tile.fmt-jpeg { background-color: rgba(245, 158, 11, .12); border-color: rgba(245, 158, 11, .22); }
        .assoc-tile.fmt-jpeg .assoc-tile-text { color: #f6b84c; }
        .assoc-tile.fmt-png { background-color: rgba(56, 189, 248, .12); border-color: rgba(56, 189, 248, .22); }
        .assoc-tile.fmt-png .assoc-tile-text { color: #6dd3ff; }
        .assoc-tile.fmt-webp { background-color: rgba(52, 211, 153, .11); border-color: rgba(52, 211, 153, .22); }
        .assoc-tile.fmt-webp .assoc-tile-text { color: #6ee7b7; }
        .assoc-tile.fmt-gif { background-color: rgba(167, 139, 250, .12); border-color: rgba(167, 139, 250, .22); }
        .assoc-tile.fmt-gif .assoc-tile-text { color: #c4b5fd; }
        .assoc-tile.fmt-bmp { background-color: rgba(251, 146, 60, .11); border-color: rgba(251, 146, 60, .22); }
        .assoc-tile.fmt-bmp .assoc-tile-text { color: #fdba74; }
        .assoc-tile.fmt-tiff { background-color: rgba(251, 113, 133, .11); border-color: rgba(251, 113, 133, .2); }
        .assoc-tile.fmt-tiff .assoc-tile-text { color: #fda4af; }
        .assoc-tile.fmt-ico { background-color: rgba(96, 165, 250, .11); border-color: rgba(96, 165, 250, .2); }
        .assoc-tile.fmt-ico .assoc-tile-text { color: #93c5fd; }
        .assoc-tile.fmt-cur { background-color: rgba(129, 140, 248, .11); border-color: rgba(129, 140, 248, .2); }
        .assoc-tile.fmt-cur .assoc-tile-text { color: #a5b4fc; }
        .assoc-tile.fmt-qoi { background-color: rgba(232, 121, 249, .11); border-color: rgba(232, 121, 249, .2); }
        .assoc-tile.fmt-qoi .assoc-tile-text { color: #f0abfc; }
        .assoc-tile.fmt-pnm { background-color: rgba(74, 222, 128, .1); border-color: rgba(74, 222, 128, .2); }
        .assoc-tile.fmt-pnm .assoc-tile-text { color: #86efac; }
        .assoc-tile.fmt-jp2 { background-color: rgba(56, 189, 248, .1); border-color: rgba(56, 189, 248, .2); }
        .assoc-tile.fmt-jp2 .assoc-tile-text { color: #7dd3fc; }
        .assoc-tile.fmt-jbig2 { background-color: rgba(248, 113, 113, .1); border-color: rgba(248, 113, 113, .2); }
        .assoc-tile.fmt-jbig2 .assoc-tile-text { color: #fca5a5; }
        .assoc-tile.fmt-heif { background-color: rgba(167, 139, 250, .11); border-color: rgba(167, 139, 250, .2); }
        .assoc-tile.fmt-heif .assoc-tile-text { color: #a78bfa; }
        .assoc-tile.fmt-avif { background-color: rgba(244, 114, 182, .1); border-color: rgba(244, 114, 182, .2); }
        .assoc-tile.fmt-avif .assoc-tile-text { color: #f9a8d4; }

        .assoc-row-main {
            flex: 1;
            min-width: 0;
            display: flex;
            flex-direction: column;
            gap: 2px;
        }

        .assoc-name {
            font-size: 13px;
            font-weight: 650;
            color: var(--app-text-strong);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .assoc-exts {
            font-size: 11px;
            color: var(--app-text-muted);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        /* ---------- external apps ---------- */

        .apps-list {
            display: flex;
            flex-direction: column;
            gap: 10px;
        }

        .app-card {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 13px;
            padding: 13px 14px;
            border-radius: 8px;
            background-color: var(--app-panel);
            border: 1px solid var(--app-border);
        }

        .app-icon {
            width: 42px;
            height: 42px;
            border-radius: 6px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            justify-content: center;
            background-color: rgba(79, 141, 247, .12);
            border: 1px solid rgba(79, 141, 247, .22);
            color: #8ec5ff;
        }

        .app-icon.alt {
            background-color: rgba(126, 99, 255, .12);
            border-color: rgba(126, 99, 255, .22);
            color: #c4b5fd;
        }

        .app-main {
            flex: 1;
            min-width: 0;
            display: flex;
            flex-direction: column;
            gap: 2px;
        }

        .app-name {
            font-size: 13px;
            font-weight: 650;
            color: var(--app-text-strong);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .app-path {
            font-size: 11px;
            color: var(--app-text-muted);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .arg-chip {
            margin-top: 6px;
            align-self: flex-start;
            display: flex;
            align-items: center;
            gap: 5px;
            padding: 3px 8px;
            border-radius: 4px;
            background-color: var(--app-chip-bg);
            border: 1px solid var(--app-border-soft);
            font-size: 10px;
            color: var(--app-text-dim);
            max-width: 100%;
            overflow: hidden;
            white-space: nowrap;
        }

        .arg-chip-value {
            color: var(--app-accent-text-soft);
            font-family: Consolas, monospace;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .app-actions {
            display: flex;
            align-items: center;
            gap: 2px;
            flex-shrink: 0;
        }

        .settings-icon-btn {
            width: 34px;
            height: 32px;
            padding: 0;
            justify-content: center;
            background-color: transparent;
            color: var(--app-text-muted);
        }

        .settings-empty {
            width: 100%;
            padding: 34px 20px;
            border-radius: 8px;
            background-color: var(--app-panel);
            border: 1px solid var(--app-border);
        }

        /* ---------- browsing preferences ---------- */

        .browse-setting-card {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 13px;
            padding: 14px 16px;
            border-radius: 8px;
            background-color: var(--app-panel);
            border: 1px solid var(--app-border);
        }

        .browse-setting-icon {
            width: 42px;
            height: 42px;
            border-radius: 6px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            justify-content: center;
            background-color: rgba(79, 141, 247, .12);
            border: 1px solid rgba(79, 141, 247, .22);
            color: #8ec5ff;
        }

        .browse-setting-main {
            flex: 1;
            min-width: 0;
            display: flex;
            flex-direction: column;
            gap: 2px;
        }

        .browse-setting-title {
            font-size: 13px;
            font-weight: 650;
            color: var(--app-text-strong);
        }

        .browse-setting-desc {
            font-size: 11px;
            color: var(--app-text-muted);
        }

        .browse-preview-card {
            flex-direction: column;
            align-items: stretch;
            gap: 12px;
        }

        .browse-preview-head {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 13px;
        }

        .settings-preview-cap,
        .settings-language {
            align-self: flex-start;
            max-width: 100%;
        }

        /* ---------- add/edit dialog ---------- */

        .settings-dialog-scrim {
            position: absolute;
            left: 0;
            top: 0;
            width: 100%;
            height: 100%;
            z-index: 200;
            background-color: rgba(3, 5, 9, 0.62);
            display: flex;
            align-items: center;
            justify-content: center;
        }

        .settings-dialog {
            width: 472px;
            max-width: calc(100% - 40px);
            border-radius: 10px;
            padding: 20px 22px 18px 22px;
            display: flex;
            flex-direction: column;
            gap: 14px;
            background-color: var(--app-panel);
            border: 1px solid var(--app-sheet-border);
            box-shadow: 0 30px 90px rgba(0, 0, 0, 0.62);
        }

        .settings-dialog-head {
            display: flex;
            align-items: center;
            gap: 12px;
        }

        .settings-dialog-icon {
            width: 38px;
            height: 38px;
            border-radius: 6px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            justify-content: center;
            background-color: var(--app-accent-soft);
            border: 1px solid rgba(79, 141, 247, .22);
            color: var(--app-accent-text-soft);
        }

        .settings-dialog-title {
            font-size: 15px;
            font-weight: 700;
            color: var(--app-text-strong);
        }

        .settings-dialog-body {
            display: flex;
            flex-direction: column;
            gap: 12px;
        }

        .settings-dialog-foot {
            display: flex;
            justify-content: flex-end;
            gap: 8px;
            padding-top: 4px;
        }

        .settings-path-row {
            display: flex;
            align-items: center;
            gap: 8px;
            width: 100%;
        }

        .settings-path-row .settings-path-input {
            flex: 1;
            min-width: 0;
        }

        .settings-browse-btn {
            flex-shrink: 0;
            white-space: nowrap;
            gap: 6px;
        }

        /* ------------------------------------------------ QR extraction */

        .qr-overlay {
            position: fixed;
            left: 0;
            top: 0;
            width: 100%;
            height: 100%;
            z-index: 210;
            padding: 18px;
            display: flex;
            align-items: center;
            justify-content: center;
            background-color: rgba(3, 5, 9, 0.64);
            animation: app-fade-in 130ms ease-out;
        }

        .qr-dialog {
            width: 520px;
            max-width: 100%;
            max-height: min(78vh, 660px);
            border-radius: 10px;
            overflow: hidden;
            display: flex;
            flex-direction: column;
            background-color: var(--app-panel);
            border: 1px solid var(--app-sheet-border);
            box-shadow: 0 30px 90px rgba(0, 0, 0, 0.58);
        }

        .qr-dialog-head {
            flex-shrink: 0;
            display: flex;
            align-items: center;
            gap: 11px;
            padding: 14px 12px 12px 16px;
            border-bottom: 1px solid var(--app-border-soft);
        }

        .qr-dialog-icon {
            width: 34px;
            height: 34px;
            flex-shrink: 0;
            border-radius: 6px;
            display: flex;
            align-items: center;
            justify-content: center;
            background-color: var(--app-accent-soft);
            border: 1px solid rgba(79, 141, 247, 0.22);
            color: var(--app-accent-text-soft);
        }

        .qr-dialog-titles {
            flex: 1;
            min-width: 0;
            display: flex;
            flex-direction: column;
            gap: 2px;
        }

        .qr-dialog-title {
            font-size: 15px;
            font-weight: 700;
            color: var(--app-text-strong);
        }

        .qr-dialog-sub {
            font-size: 11px;
            color: var(--app-text-muted);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .qr-dialog-body {
            flex: 1;
            min-height: 0;
            overflow-y: auto;
            padding: 16px;
            display: flex;
            flex-direction: column;
            gap: 12px;
        }

        .qr-dialog-foot {
            flex-shrink: 0;
            display: flex;
            align-items: center;
            gap: 10px;
            padding: 10px 16px;
            border-top: 1px solid var(--app-border-soft);
        }

        .qr-foot-spacer {
            flex: 1;
        }

        .qr-count {
            font-size: 11px;
            color: var(--app-text-muted);
        }

        .qr-status {
            min-height: 190px;
            padding: 24px 12px;
            display: flex;
            flex-direction: column;
            align-items: center;
            justify-content: center;
            gap: 10px;
            text-align: center;
        }

        .qr-status-icon {
            width: 48px;
            height: 48px;
            border-radius: 8px;
            display: flex;
            align-items: center;
            justify-content: center;
            background-color: var(--app-surface-muted);
            color: var(--app-text-muted);
        }

        .qr-status-icon.loading {
            background-color: transparent;
            color: var(--app-accent-text-soft);
            animation: app-spin 900ms linear infinite;
        }

        .qr-status-icon.error {
            background-color: var(--app-danger-icon-bg);
            color: var(--app-danger-icon);
        }

        .qr-status-title {
            font-size: 14px;
            font-weight: 700;
            color: var(--app-text-strong);
        }

        .qr-status-text {
            max-width: 380px;
            font-size: 12px;
            line-height: 1.55;
            color: var(--app-text-muted);
            word-break: break-word;
        }

        .qr-results {
            display: flex;
            flex-direction: column;
            gap: 10px;
        }

        .qr-result {
            padding: 12px;
            border-radius: 8px;
            display: flex;
            flex-direction: column;
            gap: 8px;
            background-color: var(--app-surface-raised);
            border: 1px solid var(--app-border-soft);
        }

        .qr-result-head {
            display: flex;
            align-items: center;
            gap: 8px;
        }

        .qr-result-index {
            flex: 1;
            min-width: 0;
            font-size: 11px;
            font-weight: 700;
            letter-spacing: 0.4px;
            color: var(--app-text-muted);
        }

        .qr-result-actions {
            display: flex;
            align-items: center;
            gap: 6px;
            flex-shrink: 0;
        }

        .qr-result-text {
            font-size: 13px;
            line-height: 1.5;
            color: var(--app-text);
            white-space: pre-wrap;
            word-break: break-word;
        }

        /* ------------------------------------------------ motion */

        @keyframes app-spin {
            from { transform: rotate(0deg); }
            to { transform: rotate(360deg); }
        }

        @keyframes app-fade-in {
            from { opacity: 0; }
        }

        @keyframes app-pop-in {
            from { opacity: 0; transform: scale(0.94); }
        }

        @keyframes app-menu-in {
            from { opacity: 0; transform: scale(0.96) translateY(-4px); }
        }

        @keyframes app-slide-up {
            from { opacity: 0; transform: translateY(10px); }
        }

        @keyframes app-info-in {
            from { opacity: 0; transform: translateX(24px); }
        }

        @keyframes app-sidebar-in {
            from { transform: translateX(-104%); }
        }
        """;
}
