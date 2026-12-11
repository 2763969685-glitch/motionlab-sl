/**
 * MotionKit — Zero-Dependency Micro-Interaction Runtime
 * Drop into any Vanilla JS, React, Vue, Next.js, or Obsidian plugin project.
 *
 * Declarative usage:
 *   <button data-mk="magnetic ripple">Click me</button>
 *   <div data-mk="tilt spotlight">...</div>
 *   <ul data-mk-stagger>...</ul>
 *   MotionKit.init();
 */
(function (global) {
  'use strict';

  const prefersReduced = () =>
    typeof window !== 'undefined' &&
    window.matchMedia &&
    window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  /**
   * 1. Magnetic pull toward cursor with spring snap-back
   */
  function attachMagnetic(el, { strength = 0.28, maxOffset = 14 } = {}) {
    if (!el || el.__mkMagnetic) return;
    el.__mkMagnetic = true;

    const onMove = (e) => {
      if (prefersReduced()) return;
      const rect = el.getBoundingClientRect();
      const dx = (e.clientX - (rect.left + rect.width / 2)) * strength;
      const dy = (e.clientY - (rect.top + rect.height / 2)) * strength;
      const cx = Math.max(-maxOffset, Math.min(maxOffset, dx));
      const cy = Math.max(-maxOffset, Math.min(maxOffset, dy));
      el.style.transition = 'transform 120ms cubic-bezier(0.22, 1, 0.36, 1)';
      el.style.transform = `translate3d(${cx.toFixed(1)}px, ${cy.toFixed(1)}px, 0)`;
    };

    const onLeave = () => {
      el.style.transition = 'transform 480ms cubic-bezier(0.34, 1.56, 0.64, 1)';
      el.style.transform = 'translate3d(0, 0, 0)';
    };

    el.addEventListener('pointermove', onMove);
    el.addEventListener('pointerleave', onLeave);
    return () => {
      el.removeEventListener('pointermove', onMove);
      el.removeEventListener('pointerleave', onLeave);
      el.__mkMagnetic = false;
    };
  }

  /**
   * 2. Tactile ripple expanding from pointer coordinates
   */
  function attachRipple(el) {
    if (!el || el.__mkRipple) return;
    el.__mkRipple = true;
    el.classList.add('mk-ripple-host');

    const onDown = (e) => {
      if (prefersReduced()) return;
      const rect = el.getBoundingClientRect();
      const size = Math.max(rect.width, rect.height) * 2.1;
      const wave = document.createElement('span');
      wave.className = 'mk-ripple-wave';
      wave.style.width = `${size}px`;
      wave.style.height = `${size}px`;
      wave.style.left = `${e.clientX - rect.left}px`;
      wave.style.top = `${e.clientY - rect.top}px`;
      el.appendChild(wave);
      wave.addEventListener('animationend', () => wave.remove(), { once: true });
    };

    el.addEventListener('pointerdown', onDown);
    return () => {
      el.removeEventListener('pointerdown', onDown);
      el.__mkRipple = false;
    };
  }

  /**
   * 3. 3D perspective tilt card with glare coordinate CSS vars
   */
  function attachTilt3D(el, { maxTilt = 11, perspective = 750, scale = 1.02 } = {}) {
    if (!el || el.__mkTilt) return;
    el.__mkTilt = true;

    const onMove = (e) => {
      if (prefersReduced()) return;
      const rect = el.getBoundingClientRect();
      const px = (e.clientX - rect.left) / rect.width;
      const py = (e.clientY - rect.top) / rect.height;
      const rx = (0.5 - py) * maxTilt * 2;
      const ry = (px - 0.5) * maxTilt * 2;
      el.style.setProperty('--mk-mx', `${(px * 100).toFixed(1)}%`);
      el.style.setProperty('--mk-my', `${(py * 100).toFixed(1)}%`);
      el.style.transition = 'transform 110ms ease-out';
      el.style.transform = `perspective(${perspective}px) rotateX(${rx.toFixed(2)}deg) rotateY(${ry.toFixed(2)}deg) scale3d(${scale}, ${scale}, ${scale})`;
    };

    const onLeave = () => {
      el.style.transition = 'transform 520ms cubic-bezier(0.34, 1.56, 0.64, 1)';
      el.style.transform = `perspective(${perspective}px) rotateX(0deg) rotateY(0deg) scale3d(1, 1, 1)`;
    };

    el.addEventListener('pointermove', onMove);
    el.addEventListener('pointerleave', onLeave);
    return () => {
      el.removeEventListener('pointermove', onMove);
      el.removeEventListener('pointerleave', onLeave);
      el.__mkTilt = false;
    };
  }

  /**
   * 4. Cursor spotlight tracker (pairs with .mk-spotlight CSS)
   */
  function attachSpotlight(el) {
    if (!el || el.__mkSpotlight) return;
    el.__mkSpotlight = true;
    el.classList.add('mk-spotlight');

    const onMove = (e) => {
      const rect = el.getBoundingClientRect();
      el.style.setProperty('--mk-mx', `${(e.clientX - rect.left).toFixed(1)}px`);
      el.style.setProperty('--mk-my', `${(e.clientY - rect.top).toFixed(1)}px`);
    };

    el.addEventListener('pointermove', onMove);
    return () => {
      el.removeEventListener('pointermove', onMove);
      el.__mkSpotlight = false;
    };
  }

  /**
   * 5. Text scramble decoder animation
   */
  function scrambleText(el, targetText, { duration = 520, chars = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789#$%&*' } = {}) {
    if (!el) return;
    const finalStr = targetText ?? el.dataset.mkText ?? el.textContent;
    if (prefersReduced()) {
      el.textContent = finalStr;
      return;
    }
    const start = performance.now();
    const len = finalStr.length;

    function frame(now) {
      const progress = Math.min(1, (now - start) / duration);
      const revealed = Math.floor(progress * len);
      let out = '';
      for (let i = 0; i < len; i++) {
        if (finalStr[i] === ' ') {
          out += ' ';
        } else if (i < revealed) {
          out += finalStr[i];
        } else {
          out += chars[Math.floor(Math.random() * chars.length)];
        }
      }
      el.textContent = out;
      if (progress < 1) requestAnimationFrame(frame);
      else el.textContent = finalStr;
    }
    requestAnimationFrame(frame);
  }

  /**
   * 6. Animated counter (smooth ease-out numeric roll)
   */
  function countUp(el, toValue, { fromValue = 0, duration = 680, prefix = '', suffix = '', decimals = 0 } = {}) {
    if (!el) return;
    if (prefersReduced()) {
      el.textContent = `${prefix}${toValue.toFixed(decimals)}${suffix}`;
      return;
    }
    const start = performance.now();
    const diff = toValue - fromValue;
    function frame(now) {
      const t = Math.min(1, (now - start) / duration);
      const eased = 1 - Math.pow(1 - t, 3);
      const val = fromValue + diff * eased;
      el.textContent = `${prefix}${val.toFixed(decimals).replace(/\B(?=(\d{3})+(?!\d))/g, ',')}${suffix}`;
      if (t < 1) requestAnimationFrame(frame);
    }
    requestAnimationFrame(frame);
  }

  /**
   * 7. Trigger shake feedback on any element
   */
  function triggerShake(el) {
    if (!el) return;
    el.classList.remove('mk-shake');
    void el.offsetWidth;
    el.classList.add('mk-shake');
  }

  /**
   * 8. Staggered reveal via IntersectionObserver
   */
  function observeStagger(root = document) {
    const groups = root.querySelectorAll('[data-mk-stagger]');
    groups.forEach((group) => {
      Array.from(group.children).forEach((child, idx) => {
        child.style.setProperty('--mk-i', idx);
      });
    });

    if (typeof IntersectionObserver === 'undefined') {
      groups.forEach((g) => g.classList.add('is-visible'));
      return;
    }

    const io = new IntersectionObserver(
      (entries) => {
        entries.forEach((entry) => {
          if (entry.isIntersecting) {
            entry.target.classList.add('is-visible');
            io.unobserve(entry.target);
          }
        });
      },
      { threshold: 0.12 }
    );
    groups.forEach((g) => io.observe(g));
  }

  /**
   * Auto-initialize declarative data-mk="..." attributes
   */
  function init(root = document) {
    root.querySelectorAll('[data-mk]').forEach((el) => {
      const tokens = el.dataset.mk.split(/\s+/).filter(Boolean);
      if (tokens.includes('magnetic')) attachMagnetic(el);
      if (tokens.includes('ripple')) attachRipple(el);
      if (tokens.includes('tilt')) attachTilt3D(el);
      if (tokens.includes('spotlight')) attachSpotlight(el);
    });
    observeStagger(root);
  }

  const api = {
    init,
    attachMagnetic,
    attachRipple,
    attachTilt3D,
    attachSpotlight,
    scrambleText,
    countUp,
    triggerShake,
    observeStagger,
  };

  if (typeof module !== 'undefined' && module.exports) {
    module.exports = api;
  } else {
    global.MotionKit = api;
  }
})(typeof window !== 'undefined' ? window : globalThis);
