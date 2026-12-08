// 自定义棱镜双环加载 SVG
export const fourDotsSpinnerSvg = `
  <svg xmlns="http://www.w3.org/2000/svg" width="38" height="38" viewBox="0 0 38 38" fill="none">
    <style>
      .art-ring-outer {
        transform-origin: 19px 19px;
        animation: artSpin 1.1s cubic-bezier(0.45, 0.05, 0.55, 0.95) infinite;
      }
      .art-ring-core {
        transform-origin: 19px 19px;
        animation: artPulse 1.4s ease-in-out infinite;
      }
      @keyframes artSpin {
        100% { transform: rotate(360deg); }
      }
      @keyframes artPulse {
        0%, 100% { opacity: 0.45; transform: scale(0.88); }
        50% { opacity: 1; transform: scale(1); }
      }
    </style>
    <circle cx="19" cy="19" r="15" stroke="var(--theme-color)" stroke-opacity="0.16" stroke-width="2.5"/>
    <path class="art-ring-outer" d="M19 4A15 15 0 0 1 34 19" stroke="var(--theme-color)" stroke-width="2.5" stroke-linecap="round"/>
    <path class="art-ring-core" d="M19 13.5L23.5 19L19 24.5L14.5 19L19 13.5Z" fill="var(--theme-color)"/>
  </svg>
`
