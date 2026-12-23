namespace Picasa.AwA.App;

internal static class AppStyles
{
    public const string Css = """
        .picasa-app {
            width: 100%;
            height: 100%;
            display: flex;
            flex-direction: column;
            overflow: hidden;
            background-color: #0b0d10;
            color: #eef1f6;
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
            padding-right: 14px;
            background-color: #111419;
            border-bottom: 1px solid rgba(255, 255, 255, 0.07);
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
            color: #f7f9fc;
            white-space: nowrap;
        }

        .brand-subtitle {
            font-size: 11px;
            color: #8a93a3;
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
            color: #aeb7c6;
            cursor: pointer;
            transition: background-color 140ms ease, color 140ms ease;
        }

        .icon-btn:hover {
            background-color: rgba(255, 255, 255, 0.08);
            color: #ffffff;
        }

        .icon-btn.active {
            background-color: rgba(79, 141, 247, 0.18);
            color: #9dc0ff;
        }

        .icon-btn.favorited {
            color: #ff6b81;
            background-color: rgba(255, 107, 129, 0.12);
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
            background-color: rgba(255, 255, 255, 0.07);
            color: #e8ecf3;
        }

        .btn.soft:hover {
            background-color: rgba(255, 255, 255, 0.13);
            color: #ffffff;
        }

        .btn.ghost {
            color: #b7c0cf;
            background-color: transparent;
        }

        .btn.ghost:hover {
            background-color: rgba(255, 255, 255, 0.08);
            color: #ffffff;
        }

        .btn.accent {
            background-color: #4f8df7;
            color: #ffffff;
            box-shadow: 0 4px 14px rgba(79, 141, 247, 0.25);
        }

        .btn.accent:hover {
            background-color: #659dfb;
        }

        .btn.danger {
            background-color: rgba(239, 91, 108, 0.15);
            color: #ff9aa7;
        }

        .btn.danger:hover {
            background-color: rgba(239, 91, 108, 0.24);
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
            background-color: rgba(255, 255, 255, 0.055);
            color: #c4ccd9;
            font-size: 12px;
            font-weight: 600;
            cursor: pointer;
            white-space: nowrap;
            flex-shrink: 0;
            transition: background-color 140ms ease, color 140ms ease;
        }

        .chip-btn:hover {
            background-color: rgba(255, 255, 255, 0.1);
            color: #ffffff;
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
            background-color: rgba(255, 255, 255, 0.06);
            border: 1px solid rgba(255, 255, 255, 0.06);
            color: #7f8999;
        }

        .search-input {
            flex: 1;
            min-width: 0;
            height: 32px;
            padding: 0;
            border: 0;
            outline: none;
            background-color: transparent;
            color: #f2f5fa;
            font-size: 13px;
        }

        .search-input::placeholder {
            color: #7f8999;
        }

        /* ------------------------------------------------ library view */

        .library-root {
            flex: 1;
            min-height: 0;
            display: flex;
            position: relative;
            background-color: #0b0d10;
        }

        .sidebar {
            width: 238px;
            flex-shrink: 0;
            display: flex;
            flex-direction: column;
            gap: 4px;
            padding: 12px 10px 14px 10px;
            background-color: #0e1115;
            border-right: 1px solid rgba(255, 255, 255, 0.065);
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
            color: #6f7989;
        }

        .side-item {
            height: 38px;
            padding-left: 10px;
            padding-right: 10px;
            border-radius: 9px;
            display: flex;
            align-items: center;
            gap: 10px;
            color: #b3bccb;
            font-size: 13px;
            font-weight: 500;
            cursor: pointer;
            flex-shrink: 0;
            transition: background-color 120ms ease, color 120ms ease;
        }

        .side-item:hover {
            background-color: rgba(255, 255, 255, 0.06);
            color: #ffffff;
        }

        .side-item.active {
            background-color: rgba(79, 141, 247, 0.16);
            color: #c5dcff;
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
            color: #768191;
            flex-shrink: 0;
        }

        .side-divider {
            height: 1px;
            margin-top: 6px;
            margin-bottom: 6px;
            background-color: rgba(255, 255, 255, 0.06);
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
            border-radius: 10px;
            display: flex;
            align-items: center;
            justify-content: center;
            gap: 8px;
            background-color: rgba(79, 141, 247, 0.14);
            color: #b7d2ff;
            font-size: 13px;
            font-weight: 600;
            cursor: pointer;
        }

        .sidebar-open-btn:hover {
            background-color: rgba(79, 141, 247, 0.22);
        }

        .sidebar-hint {
            padding-left: 6px;
            padding-right: 6px;
            font-size: 11px;
            color: #667080;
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
            background-color: #0f1216;
            border-bottom: 1px solid rgba(255, 255, 255, 0.055);
        }

        .library-heading {
            font-size: 15px;
            font-weight: 650;
            color: #f4f7fb;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
            flex-shrink: 1;
        }

        .library-meta {
            font-size: 12px;
            color: #7f8999;
            white-space: nowrap;
            flex-shrink: 0;
        }

        .grid-scroll {
            flex: 1;
            min-height: 0;
            overflow-y: auto;
            overflow-x: hidden;
            background-color: #0b0d10;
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
            color: #dde3ed;
            font-size: 13px;
            font-weight: 650;
            white-space: nowrap;
        }

        .grid-group-count {
            color: #747e8e;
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
            color: #7f8999;
            padding: 40px;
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
            background-color: rgba(255, 255, 255, 0.055);
        }

        .tile.selected {
            background-color: rgba(79, 141, 247, 0.17);
        }

        .tile-frame {
            background-color: #15181e;
            border: 1px solid rgba(255, 255, 255, 0.055);
            border-radius: 9px;
            overflow: hidden;
            display: flex;
            align-items: center;
            justify-content: center;
            position: relative;
            flex-shrink: 0;
        }

        .tile.selected .tile-frame {
            border-color: #5f9cff;
            background-color: #181e29;
        }

        .tile-image {
            width: 100%;
            height: 100%;
            object-fit: contain;
        }

        .tile-placeholder {
            width: 100%;
            height: 100%;
            display: flex;
            align-items: center;
            justify-content: center;
            color: #566173;
            background-color: #14171c;
        }

        .tile-placeholder.error {
            color: #d7737f;
        }

        .tile-badge {
            position: absolute;
            top: 6px;
            right: 6px;
            height: 20px;
            padding-left: 7px;
            padding-right: 7px;
            border-radius: 6px;
            background-color: rgba(8, 10, 14, 0.78);
            color: #d7e3f7;
            font-size: 10px;
            font-weight: 650;
            display: flex;
            align-items: center;
            white-space: nowrap;
        }

        .tile-badge.hdr {
            background-color: rgba(78, 52, 120, 0.86);
            color: #e5d5ff;
        }

        .tile-badge.error {
            background-color: rgba(110, 34, 44, 0.88);
            color: #ffc9d0;
        }

        .tile-caption {
            height: 28px;
            padding-top: 6px;
            padding-left: 3px;
            padding-right: 3px;
            font-size: 12px;
            color: #b2bbca;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
            flex-shrink: 0;
        }

        .tile.selected .tile-caption {
            color: #e2edff;
        }

        .selection-bar {
            height: 54px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            gap: 10px;
            padding-left: 20px;
            padding-right: 16px;
            background-color: #12161c;
            border-top: 1px solid rgba(255, 255, 255, 0.07);
        }

        .selection-name {
            flex: 1;
            min-width: 0;
            font-size: 13px;
            color: #dde4ef;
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
            background-color: #0b0d10;
        }

        .empty-mark {
            width: 72px;
            height: 72px;
            border-radius: 22px;
            background-color: rgba(79, 141, 247, 0.13);
            color: #86b1ff;
            display: flex;
            align-items: center;
            justify-content: center;
            margin-bottom: 4px;
        }

        .empty-title {
            font-size: 21px;
            font-weight: 700;
            color: #f5f8fc;
        }

        .empty-desc {
            font-size: 13px;
            color: #8d97a7;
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
            color: #667080;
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
            color: #f5f8fc;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .file-sub {
            font-size: 11px;
            color: #8791a1;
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
            color: #d7deea;
            font-size: 13px;
            font-weight: 600;
            cursor: pointer;
            flex-shrink: 0;
            transition: background-color 140ms ease, color 140ms ease;
        }

        .back-btn:hover {
            background-color: rgba(255, 255, 255, 0.08);
            color: #ffffff;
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
            color: #dce4f0;
            font-size: 12px;
            font-weight: 650;
            white-space: nowrap;
            cursor: pointer;
            background-color: rgba(255, 255, 255, 0.05);
        }

        .zoom-chip:hover {
            background-color: rgba(255, 255, 255, 0.1);
        }

        .viewer-body {
            flex: 1;
            min-height: 0;
            display: flex;
            flex-direction: column;
            background-color: #0b0d10;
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
            background-color: #0e1013;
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
            color: rgba(255, 255, 255, 0.78);
            background-color: rgba(16, 19, 24, 0.55);
            cursor: pointer;
            transition: background-color 140ms ease, color 140ms ease;
        }

        .stage-nav:hover {
            background-color: rgba(36, 43, 55, 0.9);
            color: #ffffff;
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
            bottom: 18px;
            transform: translateX(-50%);
            height: 34px;
            padding-left: 12px;
            padding-right: 14px;
            border-radius: 17px;
            display: flex;
            align-items: center;
            gap: 8px;
            background-color: rgba(17, 20, 26, 0.9);
            border: 1px solid rgba(255, 255, 255, 0.08);
            color: #dce4f0;
            font-size: 12px;
            font-weight: 550;
            white-space: nowrap;
            pointer-events: none;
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
            background-color: #151920;
            border: 1px solid rgba(255, 255, 255, 0.09);
            box-shadow: 0 20px 50px rgba(0, 0, 0, 0.45);
        }

        .stage-error-icon {
            width: 46px;
            height: 46px;
            border-radius: 14px;
            background-color: rgba(239, 91, 108, 0.14);
            color: #ff8c9b;
            display: flex;
            align-items: center;
            justify-content: center;
            margin-bottom: 2px;
        }

        .stage-error-title {
            font-size: 15px;
            font-weight: 700;
            color: #f6f8fb;
        }

        .stage-error-msg {
            font-size: 12px;
            color: #98a2b2;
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
            background-color: rgba(13, 16, 21, 0.82);
            color: #b4bfce;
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
            background-color: rgba(31, 37, 48, 0.9);
            color: #d9e2ef;
            font-size: 11px;
            font-weight: 600;
            display: flex;
            align-items: center;
            gap: 5px;
            white-space: nowrap;
        }

        .stage-pill.accent {
            background-color: rgba(79, 141, 247, 0.24);
            color: #c7ddff;
        }

        .stage-pill.hdr {
            background-color: rgba(100, 70, 160, 0.55);
            color: #eadbff;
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
            background-color: rgba(15, 18, 23, 0.92);
            border: 1px solid rgba(255, 255, 255, 0.08);
            color: #dce4f0;
            font-size: 12px;
            font-weight: 600;
            white-space: nowrap;
            box-shadow: 0 8px 22px rgba(0, 0, 0, 0.35);
        }

        .pager-btn {
            width: 28px;
            height: 26px;
            border-radius: 13px;
            display: flex;
            align-items: center;
            justify-content: center;
            color: #cbd5e3;
            cursor: pointer;
        }

        .pager-btn:hover {
            background-color: rgba(255, 255, 255, 0.1);
            color: #ffffff;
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
            background-color: #101318;
            border-left: 1px solid rgba(255, 255, 255, 0.07);
            overflow: hidden;
            z-index: 20;
        }

        .info-header {
            height: 48px;
            flex-shrink: 0;
            display: flex;
            align-items: center;
            padding-left: 16px;
            padding-right: 8px;
            gap: 8px;
            border-bottom: 1px solid rgba(255, 255, 255, 0.06);
        }

        .info-title {
            flex: 1;
            font-size: 13px;
            font-weight: 700;
            color: #f2f5fa;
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
            border-bottom: 1px solid rgba(255, 255, 255, 0.055);
        }

        .info-section-title {
            font-size: 11px;
            font-weight: 700;
            letter-spacing: 0.8px;
            color: #738092;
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
            color: #7d8899;
        }

        .info-value {
            flex: 1;
            min-width: 0;
            color: #dde4ef;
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
            color: #7f8999;
            padding-top: 8px;
        }

        .info-hint {
            font-size: 11px;
            color: #6f7a8b;
            line-height: 1.5;
        }

        .filmstrip {
            height: 126px;
            flex-shrink: 0;
            background-color: #0d0f13;
            border-top: 1px solid rgba(255, 255, 255, 0.07);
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
            background-color: #0b0d10;
            border-top: 1px solid rgba(255, 255, 255, 0.045);
            font-size: 11px;
            color: #7e8898;
            white-space: nowrap;
            overflow: hidden;
        }

        .status-file {
            color: #c9d2df;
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
            color: #9fc0ff;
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
            background-color: rgba(27, 33, 44, 0.96);
            border: 1px solid rgba(255, 255, 255, 0.1);
            color: #edf2fa;
            font-size: 12px;
            font-weight: 550;
            box-shadow: 0 10px 30px rgba(0, 0, 0, 0.45);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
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
                box-shadow: -18px 0 40px rgba(0, 0, 0, 0.45);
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
                box-shadow: 18px 0 40px rgba(0, 0, 0, 0.45);
            }

            .sidebar.open {
                transform: translateX(0);
            }

            .sidebar-scrim {
                display: block;
                position: absolute;
                left: 0;
                right: 0;
                top: 0;
                bottom: 0;
                background-color: rgba(0, 0, 0, 0.52);
                z-index: 35;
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
                background-color: rgba(16, 19, 24, 0.42);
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

            .empty-title {
                font-size: 19px;
            }

            .stage-loading {
                bottom: 12px;
            }

            .toast-layer {
                bottom: 72px;
            }
        }

        @media (max-width: 480px) {
            .hide-narrow {
                display: none;
            }

            .file-sub {
                display: none;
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
        }
        """;
}
