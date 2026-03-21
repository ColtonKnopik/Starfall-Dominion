<template>
  <div class="online-page">
    <div class="space-background">
      <div class="stars-layer stars-1"></div>
      <div class="stars-layer stars-2"></div>
      <div class="stars-layer stars-3"></div>
      <div class="nebula"></div>
      <div class="cosmic-glow"></div>
    </div>

    <div class="particles">
      <div v-for="i in 20" :key="i" class="particle" :style="getParticleStyle(i)"></div>
    </div>

    <div class="content-wrapper">
      <!-- Header -->
      <div class="page-header">
        <div class="header-title">
          <h1 class="game-title">STARFALL</h1>
          <span class="title-sep">?</span>
          <h2 class="game-subtitle">DOMINION</h2>
          <span class="online-badge">ONLINE</span>
        </div>
        <div class="user-panel" v-if="user">
          <div class="user-info">
            <span class="user-name">{{ user.displayName }}</span>
            <span class="user-stats">{{ user.gamesWon }}W / {{ user.gamesLost }}L</span>
          </div>
          <button class="btn-ghost" @click="handleLogout">LOGOUT</button>
        </div>
      </div>

      <div class="deco-bar">
        <div class="deco-line"></div>
        <div class="deco-center">?</div>
        <div class="deco-line"></div>
      </div>

      <!-- Action Buttons -->
      <div class="action-row">
        <button class="action-card create" @click="showCreateModal = true">
          <div class="card-background"><div class="scan-line"></div><div class="card-glow create-glow"></div></div>
          <div class="card-corner tl"></div><div class="card-corner tr"></div>
          <div class="card-corner bl"></div><div class="card-corner br"></div>
          <div class="action-inner">
            <svg viewBox="0 0 24 24" class="action-icon"><path d="M12 2C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm5 11h-4v4h-2v-4H7v-2h4V7h2v4h4v2z" fill="currentColor"/></svg>
            <span>CREATE GAME</span>
          </div>
        </button>

        <button class="action-card quick" @click="handleQuickMatch" :disabled="quickMatchLoading">
          <div class="card-background"><div class="scan-line"></div><div class="card-glow quick-glow"></div></div>
          <div class="card-corner tl"></div><div class="card-corner tr"></div>
          <div class="card-corner bl"></div><div class="card-corner br"></div>
          <div class="action-inner">
            <svg viewBox="0 0 24 24" class="action-icon"><path d="M13 2L3 14h9l-1 8 10-12h-9l1-8z" fill="currentColor"/></svg>
            <span>{{ quickMatchLoading ? 'SEARCHING...' : 'QUICK MATCH' }}</span>
          </div>
        </button>

        <button class="action-card back" @click="navigateTo('/')">
          <div class="card-background"><div class="scan-line"></div><div class="card-glow back-glow"></div></div>
          <div class="card-corner tl"></div><div class="card-corner tr"></div>
          <div class="card-corner bl"></div><div class="card-corner br"></div>
          <div class="action-inner">
            <svg viewBox="0 0 24 24" class="action-icon"><path d="M20 11H7.83l5.59-5.59L12 4l-8 8 8 8 1.41-1.41L7.83 13H20v-2z" fill="currentColor"/></svg>
            <span>MAIN MENU</span>
          </div>
        </button>
      </div>

      <div v-if="error" class="error-message">{{ error }}</div>

      <!-- Game Sections -->
      <section v-if="myTurnGames.length > 0" class="game-section">
        <div class="section-header">
          <span class="section-dot active"></span>
          <h3 class="section-title">YOUR TURN</h3>
          <span class="section-count">{{ myTurnGames.length }}</span>
        </div>
        <div v-for="game in myTurnGames" :key="game.id" class="game-card active" @click="openGame(game.id)">
          <div class="card-corner tl"></div><div class="card-corner tr"></div>
          <div class="card-corner bl"></div><div class="card-corner br"></div>
          <div class="game-card-left">
            <div class="opponent-name">vs {{ getOpponentName(game) }}</div>
            <div class="game-tags"><span class="tag">{{ game.mapName }}</span></div>
          </div>
          <div class="game-card-right">
            <span class="turn-num">Turn {{ game.turn }}</span>
            <svg viewBox="0 0 24 24" class="enter-icon"><path d="M10 17l5-5-5-5v10z" fill="currentColor"/></svg>
          </div>
        </div>
      </section>

      <section v-if="waitingGames.length > 0" class="game-section">
        <div class="section-header">
          <span class="section-dot waiting"></span>
          <h3 class="section-title">WAITING FOR OPPONENT</h3>
          <span class="section-count">{{ waitingGames.length }}</span>
        </div>
        <div v-for="game in waitingGames" :key="game.id" class="game-card waiting">
          <div class="card-corner tl"></div><div class="card-corner tr"></div>
          <div class="card-corner bl"></div><div class="card-corner br"></div>
          <div class="game-card-left">
            <div class="opponent-name">Awaiting challenger...</div>
            <div class="game-tags"><span class="tag">{{ game.mapName }}</span></div>
          </div>
          <div class="game-card-right">
            <span class="status-pulse"></span>
          </div>
        </div>
      </section>

      <section v-if="opponentTurnGames.length > 0" class="game-section">
        <div class="section-header">
          <span class="section-dot opponent"></span>
          <h3 class="section-title">OPPONENT'S TURN</h3>
          <span class="section-count">{{ opponentTurnGames.length }}</span>
        </div>
        <div v-for="game in opponentTurnGames" :key="game.id" class="game-card opponent-turn" @click="openGame(game.id)">
          <div class="card-corner tl"></div><div class="card-corner tr"></div>
          <div class="card-corner bl"></div><div class="card-corner br"></div>
          <div class="game-card-left">
            <div class="opponent-name">vs {{ getOpponentName(game) }}</div>
            <div class="game-tags"><span class="tag">{{ game.mapName }}</span></div>
          </div>
          <div class="game-card-right">
            <span class="turn-num">Turn {{ game.turn }}</span>
          </div>
        </div>
      </section>

      <section v-if="openGames.length > 0" class="game-section">
        <div class="section-header">
          <span class="section-dot open"></span>
          <h3 class="section-title">OPEN GAMES</h3>
          <span class="section-count">{{ openGames.length }}</span>
        </div>
        <div v-for="game in openGames" :key="game.id" class="game-card open">
          <div class="card-corner tl"></div><div class="card-corner tr"></div>
          <div class="card-corner bl"></div><div class="card-corner br"></div>
          <div class="game-card-left">
            <div class="opponent-name">by {{ game.player1Name }}</div>
            <div class="game-tags"><span class="tag">{{ game.mapName }}</span></div>
          </div>
          <div class="game-card-right">
            <button class="btn-join" @click.stop="handleJoin(game.id)">JOIN</button>
          </div>
        </div>
      </section>

      <section v-if="completedGames.length > 0" class="game-section">
        <div class="section-header">
          <span class="section-dot completed"></span>
          <h3 class="section-title">COMPLETED</h3>
          <span class="section-count">{{ completedGames.length }}</span>
        </div>
        <div v-for="game in completedGames" :key="game.id" class="game-card completed">
          <div class="card-corner tl"></div><div class="card-corner tr"></div>
          <div class="card-corner bl"></div><div class="card-corner br"></div>
          <div class="game-card-left">
            <div class="opponent-name">vs {{ getOpponentName(game) }}</div>
            <div class="game-tags">
              <span :class="game.winnerId === user?.id ? 'badge-win' : 'badge-loss'">
                {{ game.winnerId === user?.id ? 'VICTORY' : 'DEFEAT' }}
              </span>
              <span class="tag">{{ game.victoryCondition }}</span>
            </div>
          </div>
          <div class="game-card-right">
            <span class="turn-num muted">Turn {{ game.turn }}</span>
          </div>
        </div>
      </section>

      <div v-if="loading" class="status-message">
        <span class="status-pulse"></span> Loading games...
      </div>
      <div v-if="!loading && allEmpty" class="status-message">
        No active games. Create one or join an open game to begin your campaign.
      </div>
    </div>

    <!-- Create Game Modal -->
    <div v-if="showCreateModal" class="modal-overlay" @click.self="showCreateModal = false">
      <div class="modal-card">
        <div class="card-corner tl"></div><div class="card-corner tr"></div>
        <div class="card-corner bl"></div><div class="card-corner br"></div>
        <div class="card-background"><div class="scan-line"></div></div>
        <div class="modal-inner">
          <h2 class="modal-title">CREATE GAME</h2>
          <div class="form-group">
            <label>SELECT MAP</label>
            <select v-model="selectedMapId">
              <option v-for="m in maps" :key="m.id" :value="m.id">{{ m.name }}</option>
            </select>
          </div>
          <div class="modal-actions">
            <button class="btn-confirm" @click="handleCreate" :disabled="!selectedMapId">DEPLOY</button>
            <button class="btn-cancel" @click="showCreateModal = false">CANCEL</button>
          </div>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted } from 'vue'

const { user, init, isLoggedIn, logout } = useAuth()
const gameApi = useGameApi()
const { getMaps } = useMapApi()

const getParticleStyle = (index: number) => {
  const seed = index * 137.5
  return {
    left: `${(seed * 1.7) % 100}%`,
    top: `${(seed * 2.3) % 100}%`,
    animationDelay: `${(index * 0.7) % 10}s`,
    animationDuration: `${12 + (index * 1.3) % 18}s`
  }
}

const myTurnGames = ref<any[]>([])
const waitingGames = ref<any[]>([])
const opponentTurnGames = ref<any[]>([])
const completedGames = ref<any[]>([])
const openGames = ref<any[]>([])
const loading = ref(true)
const error = ref('')
const showCreateModal = ref(false)
const selectedMapId = ref<number | null>(null)
const maps = ref<any[]>([])
const quickMatchLoading = ref(false)
let pollTimer: ReturnType<typeof setInterval> | null = null

const allEmpty = computed(() =>
  myTurnGames.value.length === 0 && waitingGames.value.length === 0 &&
  opponentTurnGames.value.length === 0 && completedGames.value.length === 0 &&
  openGames.value.length === 0
)

onMounted(async () => {
  init()
  if (!isLoggedIn.value) { navigateTo('/login'); return }
  try {
    const response = await getMaps()
    maps.value = response.data || []
    if (maps.value.length > 0) selectedMapId.value = maps.value[0].id
  } catch {}
  await refreshGames()
  pollTimer = setInterval(refreshGames, 15000)
})

onUnmounted(() => { if (pollTimer) clearInterval(pollTimer) })

async function refreshGames() {
  try {
    const [mt, w, ot, c, o] = await Promise.all([
      gameApi.getGames('my-turn'), gameApi.getGames('waiting'),
      gameApi.getGames('opponent-turn'), gameApi.getGames('completed'),
      gameApi.getOpenGames(),
    ])
    myTurnGames.value = mt || []
    waitingGames.value = w || []
    opponentTurnGames.value = ot || []
    completedGames.value = c || []
    openGames.value = (o || []).filter((g: any) => g.player1Id !== user.value?.id)
  } catch { error.value = 'Failed to load games' }
  finally { loading.value = false }
}

function getOpponentName(game: any) {
  return game.player1Id === user.value?.id
    ? (game.player2Name || 'Waiting...') : (game.player1Name || 'Unknown')
}

function openGame(id: number) { navigateTo(`/online/${id}`) }

async function handleCreate() {
  if (!selectedMapId.value) return
  error.value = ''
  try { await gameApi.createGame(selectedMapId.value); showCreateModal.value = false; await refreshGames() }
  catch (e: any) { error.value = e?.data?.error || 'Failed to create game' }
}

async function handleJoin(id: number) {
  error.value = ''
  try { await gameApi.joinGame(id); navigateTo(`/online/${id}`) }
  catch (e: any) { error.value = e?.data?.error || 'Failed to join game' }
}

async function handleQuickMatch() {
  quickMatchLoading.value = true; error.value = ''
  try {
    if (openGames.value.length > 0) {
      const g = await gameApi.joinGame(openGames.value[0].id); navigateTo(`/online/${g.id}`); return
    }
    if (selectedMapId.value) { await gameApi.createGame(selectedMapId.value); await refreshGames() }
  } catch (e: any) { error.value = e?.data?.error || 'Quick match failed' }
  finally { quickMatchLoading.value = false }
}

async function handleLogout() { await logout(); navigateTo('/') }
</script>

<style scoped>
@import '~/assets/css/space-theme.css';

.online-page {
  position: relative;
  width: 100vw;
  min-height: 100vh;
  background: #000;
  overflow-y: auto;
  font-family: 'Rajdhani', sans-serif;
  color: #fff;
}

.content-wrapper {
  position: relative;
  z-index: 10;
  max-width: 860px;
  margin: 0 auto;
  padding: 2.5rem 1.5rem 4rem;
}

/* Header */
.page-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  flex-wrap: wrap;
  gap: 1rem;
  margin-bottom: 1rem;
}

.header-title {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}

.game-title {
  font-family: 'Orbitron', sans-serif;
  font-size: clamp(1.5rem, 5vw, 2.5rem);
  font-weight: 900;
  margin: 0;
  letter-spacing: 0.3rem;
  background: linear-gradient(135deg, #fff 0%, #60a5fa 50%, #a78bfa 100%);
  -webkit-background-clip: text;
  -webkit-text-fill-color: transparent;
  background-clip: text;
  filter: drop-shadow(0 0 12px rgba(96, 165, 250, 0.5));
}

.title-sep {
  color: #60a5fa;
  font-size: 1.2rem;
  animation: spin-slow 20s linear infinite;
  display: inline-block;
}

@keyframes spin-slow {
  0%   { transform: rotate(0deg); }
  100% { transform: rotate(360deg); }
}

.game-subtitle {
  font-family: 'Orbitron', sans-serif;
  font-size: clamp(0.9rem, 3vw, 1.4rem);
  font-weight: 400;
  margin: 0;
  letter-spacing: 0.3rem;
  color: #93c5fd;
}

.online-badge {
  font-family: 'Orbitron', sans-serif;
  font-size: 0.6rem;
  letter-spacing: 0.15rem;
  color: #22c55e;
  border: 1px solid rgba(34, 197, 94, 0.5);
  padding: 3px 8px;
  animation: badge-glow 2s ease-in-out infinite;
}

@keyframes badge-glow {
  0%, 100% { box-shadow: 0 0 6px rgba(34, 197, 94, 0.3); }
  50%       { box-shadow: 0 0 14px rgba(34, 197, 94, 0.6); }
}

.user-panel {
  display: flex;
  align-items: center;
  gap: 1rem;
}

.user-info {
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  gap: 2px;
}

.user-name {
  font-family: 'Orbitron', sans-serif;
  font-size: 0.8rem;
  letter-spacing: 0.1rem;
  color: #60a5fa;
}

.user-stats {
  font-size: 0.75rem;
  color: rgba(147, 197, 253, 0.5);
  letter-spacing: 0.05rem;
}

.btn-ghost {
  background: transparent;
  border: 1px solid rgba(96, 165, 250, 0.3);
  color: rgba(147, 197, 253, 0.6);
  font-family: 'Orbitron', sans-serif;
  font-size: 0.6rem;
  letter-spacing: 0.15rem;
  padding: 6px 14px;
  cursor: pointer;
  transition: all 0.2s;
}

.btn-ghost:hover {
  border-color: rgba(96, 165, 250, 0.7);
  color: #93c5fd;
}

.deco-bar {
  display: flex;
  align-items: center;
  gap: 1rem;
  margin-bottom: 2rem;
}

.deco-bar .deco-line {
  flex: 1;
  height: 1px;
  background: linear-gradient(90deg, transparent, rgba(96, 165, 250, 0.4), transparent);
}

.deco-bar .deco-center {
  color: rgba(96, 165, 250, 0.5);
  font-size: 0.8rem;
}

/* Action Cards */
.action-row {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 1rem;
  margin-bottom: 2.5rem;
}

@media (max-width: 600px) {
  .action-row { grid-template-columns: 1fr; }
}

.action-card {
  position: relative;
  padding: 1.25rem 1rem;
  background: rgba(15, 15, 35, 0.5);
  border: 1px solid rgba(96, 165, 250, 0.2);
  cursor: pointer;
  transition: all 0.3s ease;
  backdrop-filter: blur(20px);
  overflow: hidden;
  clip-path: polygon(0 0, calc(100% - 12px) 0, 100% 12px, 100% 100%, 12px 100%, 0 calc(100% - 12px));
}

.action-card:hover {
  transform: translateY(-4px);
  border-color: rgba(96, 165, 250, 0.6);
  box-shadow: 0 12px 40px rgba(96, 165, 250, 0.25);
}

.action-card:disabled {
  opacity: 0.5;
  cursor: not-allowed;
  transform: none;
}

.action-card.create:hover { border-color: rgba(34, 197, 94, 0.7); box-shadow: 0 12px 40px rgba(34, 197, 94, 0.25); }
.action-card.quick:hover  { border-color: rgba(96, 165, 250, 0.7); box-shadow: 0 12px 40px rgba(96, 165, 250, 0.25); }
.action-card.back:hover   { border-color: rgba(147, 197, 253, 0.7); box-shadow: 0 12px 40px rgba(147, 197, 253, 0.2); }

.card-background {
  position: absolute;
  inset: 0;
  overflow: hidden;
  pointer-events: none;
  opacity: 0;
  transition: opacity 0.3s;
}

.action-card:hover .card-background { opacity: 1; }

.scan-line {
  position: absolute;
  top: -2px;
  left: 0;
  width: 100%;
  height: 2px;
  background: linear-gradient(90deg, transparent, rgba(96, 165, 250, 0.6), transparent);
  animation: scan-down 3s ease-in-out infinite;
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
  width: 200%;
  height: 200%;
  background: radial-gradient(circle, rgba(96, 165, 250, 0.08) 0%, transparent 70%);
}

.create-glow { background: radial-gradient(circle, rgba(34, 197, 94, 0.08) 0%, transparent 70%); }
.quick-glow  { background: radial-gradient(circle, rgba(96, 165, 250, 0.08) 0%, transparent 70%); }
.back-glow   { background: radial-gradient(circle, rgba(147, 197, 253, 0.06) 0%, transparent 70%); }

.action-inner {
  position: relative;
  z-index: 2;
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 0.5rem;
  font-family: 'Orbitron', sans-serif;
  font-size: 0.7rem;
  letter-spacing: 0.12rem;
  color: #93c5fd;
}

.action-card.create .action-inner { color: #86efac; }

.action-icon {
  width: 28px;
  height: 28px;
  filter: drop-shadow(0 0 8px currentColor);
}

/* Card corners (shared) */
.card-corner {
  position: absolute;
  width: 12px;
  height: 12px;
  border: 1px solid rgba(96, 165, 250, 0.4);
  transition: all 0.3s;
  z-index: 3;
}
.card-corner.tl { top: -1px;    left: -1px;  border-right: none; border-bottom: none; }
.card-corner.tr { top: -1px;    right: -1px; border-left: none;  border-bottom: none; }
.card-corner.bl { bottom: -1px; left: -1px;  border-right: none; border-top: none; }
.card-corner.br { bottom: -1px; right: -1px; border-left: none;  border-top: none; }
.action-card:hover .card-corner { width: 18px; height: 18px; border-color: rgba(96, 165, 250, 0.9); }
.action-card.create:hover .card-corner { border-color: rgba(34, 197, 94, 0.9); }

.error-message {
  background: rgba(255, 50, 50, 0.1);
  border: 1px solid rgba(255, 80, 80, 0.35);
  color: #ff7070;
  padding: 10px 14px;
  margin-bottom: 1.5rem;
  font-size: 0.875rem;
}

/* Game Sections */
.game-section { margin-bottom: 2rem; }

.section-header {
  display: flex;
  align-items: center;
  gap: 0.6rem;
  margin-bottom: 0.75rem;
  padding-bottom: 0.5rem;
  border-bottom: 1px solid rgba(96, 165, 250, 0.1);
}

.section-title {
  font-family: 'Orbitron', sans-serif;
  font-size: 0.7rem;
  letter-spacing: 0.2rem;
  color: rgba(147, 197, 253, 0.7);
  margin: 0;
  flex: 1;
}

.section-count {
  font-family: 'Orbitron', sans-serif;
  font-size: 0.65rem;
  color: rgba(147, 197, 253, 0.4);
  border: 1px solid rgba(96, 165, 250, 0.2);
  padding: 1px 7px;
}

.section-dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  animation: dot-pulse 2s ease-in-out infinite;
}
.section-dot.active   { background: #22c55e; box-shadow: 0 0 8px #22c55e; }
.section-dot.waiting  { background: #f59e0b; box-shadow: 0 0 8px #f59e0b; }
.section-dot.opponent { background: #60a5fa; box-shadow: 0 0 8px #60a5fa; }
.section-dot.open     { background: #a78bfa; box-shadow: 0 0 8px #a78bfa; }
.section-dot.completed { background: rgba(147, 197, 253, 0.3); }

@keyframes dot-pulse {
  0%, 100% { opacity: 1; }
  50%       { opacity: 0.4; }
}

.game-card {
  position: relative;
  background: rgba(15, 15, 35, 0.5);
  border: 1px solid rgba(96, 165, 250, 0.12);
  padding: 1rem 1.25rem;
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 0.5rem;
  cursor: pointer;
  transition: all 0.25s;
  clip-path: polygon(0 0, calc(100% - 10px) 0, 100% 10px, 100% 100%, 10px 100%, 0 calc(100% - 10px));
}

.game-card:hover { border-color: rgba(96, 165, 250, 0.35); background: rgba(20, 20, 45, 0.7); }
.game-card.active    { border-color: rgba(34, 197, 94, 0.3); }
.game-card.active:hover    { border-color: rgba(34, 197, 94, 0.6); box-shadow: 0 4px 20px rgba(34, 197, 94, 0.15); }
.game-card.waiting   { border-color: rgba(245, 158, 11, 0.2); cursor: default; }
.game-card.waiting:hover   { border-color: rgba(245, 158, 11, 0.2); background: rgba(15, 15, 35, 0.5); }
.game-card.opponent-turn { border-color: rgba(96, 165, 250, 0.2); opacity: 0.85; }
.game-card.open      { border-color: rgba(167, 139, 250, 0.2); cursor: default; }
.game-card.open:hover { border-color: rgba(167, 139, 250, 0.5); background: rgba(20, 20, 45, 0.7); }
.game-card.completed { border-color: rgba(96, 165, 250, 0.08); opacity: 0.6; cursor: default; }
.game-card.completed:hover { border-color: rgba(96, 165, 250, 0.08); background: rgba(15, 15, 35, 0.5); }

.game-card .card-corner { width: 8px; height: 8px; border-color: rgba(96, 165, 250, 0.2); }
.game-card:hover .card-corner { width: 12px; height: 12px; border-color: rgba(96, 165, 250, 0.5); }
.game-card.active .card-corner { border-color: rgba(34, 197, 94, 0.3); }
.game-card.active:hover .card-corner { border-color: rgba(34, 197, 94, 0.8); }

.game-card-left { display: flex; flex-direction: column; gap: 0.35rem; }
.game-card-right { display: flex; align-items: center; gap: 0.5rem; }

.opponent-name {
  font-family: 'Orbitron', sans-serif;
  font-size: 0.8rem;
  letter-spacing: 0.08rem;
  color: #e2e8f0;
}

.game-tags {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.tag {
  font-size: 0.72rem;
  color: rgba(147, 197, 253, 0.5);
  letter-spacing: 0.05rem;
  border: 1px solid rgba(96, 165, 250, 0.15);
  padding: 1px 6px;
}

.badge-win {
  font-size: 0.65rem;
  letter-spacing: 0.1rem;
  font-family: 'Orbitron', sans-serif;
  color: #22c55e;
  border: 1px solid rgba(34, 197, 94, 0.4);
  padding: 1px 7px;
}

.badge-loss {
  font-size: 0.65rem;
  letter-spacing: 0.1rem;
  font-family: 'Orbitron', sans-serif;
  color: #f87171;
  border: 1px solid rgba(248, 113, 113, 0.4);
  padding: 1px 7px;
}

.turn-num {
  font-family: 'Orbitron', sans-serif;
  font-size: 0.65rem;
  letter-spacing: 0.1rem;
  color: rgba(147, 197, 253, 0.6);
}

.turn-num.muted { opacity: 0.5; }

.enter-icon {
  width: 20px;
  height: 20px;
  color: rgba(96, 165, 250, 0.5);
  transition: color 0.2s, transform 0.2s;
}

.game-card:hover .enter-icon {
  color: #60a5fa;
  transform: translateX(3px);
}

.status-pulse {
  display: inline-block;
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #f59e0b;
  box-shadow: 0 0 8px #f59e0b;
  animation: dot-pulse 1.5s ease-in-out infinite;
}

.btn-join {
  background: linear-gradient(135deg, rgba(167, 139, 250, 0.25), rgba(139, 92, 246, 0.15));
  border: 1px solid rgba(167, 139, 250, 0.5);
  color: #c4b5fd;
  font-family: 'Orbitron', sans-serif;
  font-size: 0.65rem;
  letter-spacing: 0.12rem;
  padding: 5px 14px;
  cursor: pointer;
  transition: all 0.2s;
}

.btn-join:hover {
  background: linear-gradient(135deg, rgba(167, 139, 250, 0.45), rgba(139, 92, 246, 0.3));
  border-color: rgba(167, 139, 250, 0.9);
  color: #fff;
  box-shadow: 0 0 12px rgba(167, 139, 250, 0.3);
}

.status-message {
  text-align: center;
  color: rgba(147, 197, 253, 0.4);
  padding: 3rem 0;
  font-size: 0.9rem;
  letter-spacing: 0.05rem;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 0.75rem;
}

/* Modal */
.modal-overlay {
  position: fixed;
  inset: 0;
  background: rgba(0, 0, 0, 0.75);
  backdrop-filter: blur(4px);
  z-index: 200;
  display: flex;
  justify-content: center;
  align-items: center;
}

.modal-card {
  position: relative;
  background: rgba(10, 10, 28, 0.95);
  border: 1px solid rgba(96, 165, 250, 0.25);
  width: 100%;
  max-width: 420px;
  overflow: hidden;
  clip-path: polygon(0 0, calc(100% - 20px) 0, 100% 20px, 100% 100%, 20px 100%, 0 calc(100% - 20px));
}

.modal-card .card-corner { width: 14px; height: 14px; border-color: rgba(96, 165, 250, 0.5); }

.modal-inner {
  position: relative;
  z-index: 2;
  padding: 2rem;
}

.modal-title {
  font-family: 'Orbitron', sans-serif;
  font-size: 1.1rem;
  letter-spacing: 0.25rem;
  color: #fff;
  margin: 0 0 1.5rem;
}

.form-group { margin-bottom: 1.5rem; }

.form-group label {
  display: block;
  font-family: 'Orbitron', sans-serif;
  font-size: 0.65rem;
  letter-spacing: 0.15rem;
  color: rgba(147, 197, 253, 0.6);
  margin-bottom: 0.5rem;
}

.form-group select {
  width: 100%;
  background: rgba(255, 255, 255, 0.04);
  border: 1px solid rgba(96, 165, 250, 0.2);
  padding: 0.75rem 1rem;
  color: #fff;
  font-family: 'Rajdhani', sans-serif;
  font-size: 1rem;
  outline: none;
}

.modal-actions { display: flex; gap: 0.75rem; }

.btn-confirm {
  flex: 1;
  padding: 0.75rem;
  background: linear-gradient(135deg, rgba(34, 197, 94, 0.3), rgba(16, 185, 129, 0.15));
  border: 1px solid rgba(34, 197, 94, 0.5);
  color: #86efac;
  font-family: 'Orbitron', sans-serif;
  font-size: 0.72rem;
  letter-spacing: 0.15rem;
  cursor: pointer;
  transition: all 0.2s;
}

.btn-confirm:hover:not(:disabled) {
  background: linear-gradient(135deg, rgba(34, 197, 94, 0.5), rgba(16, 185, 129, 0.3));
  box-shadow: 0 0 16px rgba(34, 197, 94, 0.3);
  color: #fff;
}

.btn-confirm:disabled { opacity: 0.3; cursor: not-allowed; }

.btn-cancel {
  padding: 0.75rem 1.5rem;
  background: transparent;
  border: 1px solid rgba(96, 165, 250, 0.2);
  color: rgba(147, 197, 253, 0.5);
  font-family: 'Orbitron', sans-serif;
  font-size: 0.72rem;
  letter-spacing: 0.15rem;
  cursor: pointer;
  transition: all 0.2s;
}

.btn-cancel:hover {
  border-color: rgba(96, 165, 250, 0.5);
  color: #93c5fd;
}
</style>
