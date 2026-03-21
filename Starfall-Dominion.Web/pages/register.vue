<template>
  <div class="auth-page">
    <div class="space-background">
      <div class="stars-layer stars-1"></div>
      <div class="stars-layer stars-2"></div>
      <div class="stars-layer stars-3"></div>
      <div class="nebula"></div>
      <div class="cosmic-glow"></div>
    </div>

    <div class="particles">
      <div v-for="i in 15" :key="i" class="particle" :style="getParticleStyle(i)"></div>
    </div>

    <div class="auth-wrapper">
      <div class="title-container">
        <h1 class="game-title">STARFALL</h1>
        <h2 class="game-subtitle">
          <span v-for="(char, i) in 'DOMINION'" :key="i" class="subtitle-char" :style="`animation-delay: ${i * 0.1}s`">{{ char }}</span>
        </h2>
        <div class="title-decoration">
          <div class="deco-line left"></div>
          <div class="deco-center">✦</div>
          <div class="deco-line right"></div>
        </div>
      </div>

      <div class="auth-card">
        <div class="card-background">
          <div class="scan-line"></div>
          <div class="card-glow"></div>
        </div>
        <div class="card-corner tl"></div>
        <div class="card-corner tr"></div>
        <div class="card-corner bl"></div>
        <div class="card-corner br"></div>

        <div class="card-inner">
          <h2 class="card-title">REGISTER</h2>
          <p class="card-subtitle">Create your Commander profile</p>

          <div v-if="error" class="error-message">{{ error }}</div>

          <form @submit.prevent="handleRegister" class="auth-form">
            <div class="form-group">
              <label>DISPLAY NAME</label>
              <input v-model="displayName" type="text" placeholder="StarCommander42" required maxlength="50" />
            </div>
            <div class="form-group">
              <label>EMAIL</label>
              <input v-model="email" type="email" placeholder="commander@starfall.com" required />
            </div>
            <div class="form-group">
              <label>PASSWORD</label>
              <input v-model="password" type="password" placeholder="Min. 8 characters" required minlength="8" />
            </div>
            <div class="form-group">
              <label>CONFIRM PASSWORD</label>
              <input v-model="confirmPassword" type="password" placeholder="••••••••" required />
            </div>
            <button type="submit" class="submit-btn" :disabled="loading">
              {{ loading ? 'CREATING ACCOUNT...' : 'CREATE ACCOUNT' }}
            </button>
          </form>

          <div class="auth-links">
            <span>Already enlisted? <NuxtLink to="/login">Sign In</NuxtLink></span>
            <NuxtLink to="/">← Menu</NuxtLink>
          </div>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'

const { register, isLoggedIn } = useAuth()

const displayName = ref('')
const email = ref('')
const password = ref('')
const confirmPassword = ref('')
const error = ref('')
const loading = ref(false)

const getParticleStyle = (index: number) => {
  const seed = index * 137.5
  return {
    left: `${(seed * 1.7) % 100}%`,
    top: `${(seed * 2.3) % 100}%`,
    animationDelay: `${(index * 0.7) % 10}s`,
    animationDuration: `${12 + (index * 1.3) % 18}s`
  }
}

onMounted(() => {
  const { init } = useAuth()
  init()
  if (isLoggedIn.value) {
    navigateTo('/online')
  }
})

async function handleRegister() {
  error.value = ''

  if (password.value !== confirmPassword.value) {
    error.value = 'Passwords do not match'
    return
  }

  loading.value = true
  try {
    await register(email.value, password.value, displayName.value)
    navigateTo('/online')
  } catch (e: any) {
    error.value = e?.data?.error || 'Registration failed. Please try again.'
  } finally {
    loading.value = false
  }
}
</script>

<style scoped>
@import '~/assets/css/space-theme.css';

.auth-page {
  position: relative;
  width: 100vw;
  min-height: 100vh;
  background: #000;
  overflow: hidden;
  font-family: 'Rajdhani', sans-serif;
  color: #fff;
  display: flex;
  align-items: center;
  justify-content: center;
}

.auth-wrapper {
  position: relative;
  z-index: 10;
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 2rem;
  padding: 2rem;
  width: 100%;
  max-width: 480px;
}

.title-container { text-align: center; }

.game-title {
  font-family: 'Orbitron', sans-serif;
  font-size: clamp(2.5rem, 10vw, 5rem);
  font-weight: 900;
  margin: 0;
  letter-spacing: 0.5rem;
  background: linear-gradient(135deg, #fff 0%, #60a5fa 50%, #a78bfa 100%);
  -webkit-background-clip: text;
  -webkit-text-fill-color: transparent;
  background-clip: text;
  filter: drop-shadow(0 0 20px rgba(96, 165, 250, 0.5));
  animation: title-glow 3s ease-in-out infinite;
}

@keyframes title-glow {
  0%, 100% { filter: drop-shadow(0 0 20px rgba(96, 165, 250, 0.5)); }
  50%       { filter: drop-shadow(0 0 40px rgba(96, 165, 250, 0.8)); }
}

.game-subtitle {
  font-family: 'Orbitron', sans-serif;
  font-size: clamp(0.9rem, 3vw, 1.4rem);
  font-weight: 400;
  margin: 0.5rem 0 0;
  letter-spacing: 0.6rem;
  color: #93c5fd;
  display: flex;
  justify-content: center;
  gap: 0.2rem;
}

.subtitle-char {
  display: inline-block;
  animation: char-fade-in 0.8s ease-out both;
}

@keyframes char-fade-in {
  0%   { opacity: 0; transform: translateY(20px); }
  100% { opacity: 1; transform: translateY(0); }
}

.title-decoration {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 1rem;
  margin-top: 1rem;
}

.deco-line { height: 1px; width: 50px; }
.deco-line.left  { background: linear-gradient(90deg, transparent, #60a5fa); }
.deco-line.right { background: linear-gradient(90deg, #60a5fa, transparent); }

.deco-center {
  color: #60a5fa;
  font-size: 1.2rem;
  animation: spin-slow 20s linear infinite;
}

@keyframes spin-slow {
  0%   { transform: rotate(0deg); }
  100% { transform: rotate(360deg); }
}

.auth-card {
  position: relative;
  width: 100%;
  background: rgba(15, 15, 35, 0.6);
  border: 1px solid rgba(96, 165, 250, 0.2);
  backdrop-filter: blur(20px);
  clip-path: polygon(0 0, calc(100% - 20px) 0, 100% 20px, 100% 100%, 20px 100%, 0 calc(100% - 20px));
}

.card-background {
  position: absolute;
  inset: 0;
  overflow: hidden;
  pointer-events: none;
}

.scan-line {
  position: absolute;
  top: -2px;
  left: 0;
  width: 100%;
  height: 2px;
  background: linear-gradient(90deg, transparent, rgba(96, 165, 250, 0.6), transparent);
  animation: scan-down 4s ease-in-out infinite;
}

@keyframes scan-down {
  0%   { top: -2px; opacity: 0; }
  10%  { opacity: 1; }
  90%  { opacity: 1; }
  100% { top: 100%; opacity: 0; }
}

.card-glow {
  position: absolute;
  top: 50%;
  left: 50%;
  transform: translate(-50%, -50%);
  width: 150%;
  height: 150%;
  background: radial-gradient(circle, rgba(96, 165, 250, 0.06) 0%, transparent 70%);
}

.card-corner {
  position: absolute;
  width: 15px;
  height: 15px;
  border: 2px solid rgba(96, 165, 250, 0.5);
}
.card-corner.tl { top: -1px;    left: -1px;  border-right: none; border-bottom: none; }
.card-corner.tr { top: -1px;    right: -1px; border-left: none;  border-bottom: none; }
.card-corner.bl { bottom: -1px; left: -1px;  border-right: none; border-top: none; }
.card-corner.br { bottom: -1px; right: -1px; border-left: none;  border-top: none; }

.card-inner {
  position: relative;
  z-index: 2;
  padding: 2.5rem 2rem;
}

.card-title {
  font-family: 'Orbitron', sans-serif;
  font-size: 1.5rem;
  font-weight: 700;
  letter-spacing: 0.3rem;
  color: #fff;
  text-align: center;
  margin: 0 0 0.5rem;
}

.card-subtitle {
  color: #93c5fd;
  text-align: center;
  font-size: 0.9rem;
  margin: 0 0 1.75rem;
}

.error-message {
  background: rgba(255, 50, 50, 0.12);
  border: 1px solid rgba(255, 80, 80, 0.4);
  color: #ff7070;
  padding: 10px 14px;
  margin-bottom: 1.25rem;
  font-size: 0.875rem;
  text-align: center;
}

.auth-form {
  display: flex;
  flex-direction: column;
  gap: 1.1rem;
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
}

.form-group label {
  font-family: 'Orbitron', sans-serif;
  font-size: 0.65rem;
  letter-spacing: 0.15rem;
  color: rgba(147, 197, 253, 0.7);
  text-transform: uppercase;
}

.form-group input {
  background: rgba(255, 255, 255, 0.04);
  border: 1px solid rgba(96, 165, 250, 0.2);
  padding: 0.75rem 1rem;
  color: #fff;
  font-family: 'Rajdhani', sans-serif;
  font-size: 1rem;
  outline: none;
  transition: border-color 0.2s, box-shadow 0.2s;
}

.form-group input:focus {
  border-color: rgba(96, 165, 250, 0.6);
  box-shadow: 0 0 0 2px rgba(96, 165, 250, 0.1);
}

.form-group input::placeholder { color: rgba(255,255,255,0.2); }

.submit-btn {
  margin-top: 0.5rem;
  padding: 0.875rem;
  background: linear-gradient(135deg, rgba(59, 130, 246, 0.3), rgba(96, 165, 250, 0.15));
  border: 1px solid rgba(96, 165, 250, 0.5);
  color: #93c5fd;
  font-family: 'Orbitron', sans-serif;
  font-size: 0.85rem;
  font-weight: 700;
  letter-spacing: 0.2rem;
  cursor: pointer;
  transition: all 0.3s ease;
  text-transform: uppercase;
}

.submit-btn:hover:not(:disabled) {
  background: linear-gradient(135deg, rgba(59, 130, 246, 0.5), rgba(96, 165, 250, 0.3));
  border-color: rgba(96, 165, 250, 0.9);
  color: #fff;
  box-shadow: 0 0 20px rgba(96, 165, 250, 0.3);
}

.submit-btn:disabled { opacity: 0.4; cursor: not-allowed; }

.auth-links {
  display: flex;
  justify-content: space-between;
  margin-top: 1.5rem;
  font-size: 0.85rem;
  color: rgba(147, 197, 253, 0.6);
}

.auth-links a { color: #60a5fa; text-decoration: none; transition: color 0.2s; }
.auth-links a:hover { color: #93c5fd; }
</style>
