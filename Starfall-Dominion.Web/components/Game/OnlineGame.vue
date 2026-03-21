<template>
<div class="game-container">
  <!-- Loading Screen -->
  <div v-if="gamePhase === 'loading'" class="loading-screen">
    <div class="loading-content">
      <div class="spinner"></div>
      <h2 class="loading-title">Loading Game...</h2>
      <p class="loading-text">Connecting to the battlefield</p>
    </div>
  </div>

  <!-- Game Content -->
  <template v-else>
    <GameHeader
      :turn="gameState.turn"
      :current-player="gameState.currentPlayer"
      :player1-gold="goldState.player1.gold"
      :player1-income="goldState.player1.income"
      :player2-gold="goldState.player2.gold"
      :player2-income="goldState.player2.income"
      :doomsday-player="doomsdayState.controllingPlayer"
      :doomsday-turns="doomsdayState.turnsHeld"
      :doomsday-threshold="doomsdayState.threshold"
      @end-turn="handleEndTurn"
    />

    <div class="game-content">
      <LeftSidebar :recent-actions="recentActions" />

      <GameBoard
        ref="gameBoardRef"
        :board-size="BOARD_SIZE"
        :cols-per-row="COLS_PER_ROW"
        :units="gameState.units"
        :selected-unit-id="gameState.selectedUnit?.id || null"
        :valid-moves="validMoves"
        :valid-attacks="validAttacks"
        :placement-zone="placementZone"
        :current-player="gameState.currentPlayer"
        :get-cell-terrain="getCellTerrain"
        :get-flag-owner="getFlagOwner"
        :is-flag-contested="isFlagContested"
        :explosions="explosions"
        @cell-click="onCellClick"
      />

      <RightSidebar
        :sound-enabled="soundEnabled"
        :animation-speed="animationSpeed"
        :grid-enabled="gridEnabled"
        :game-mode="'ONLINE'"
        :map-name="rawGame?.mapName || 'Unknown'"
        @forfeit="handleForfeit"
        @menu="handleReturnToLobby"
        @toggle-sound="soundEnabled = !soundEnabled"
        @increase-speed="animationSpeed = Math.min(2, animationSpeed + 0.25)"
        @decrease-speed="animationSpeed = Math.max(0.5, animationSpeed - 0.25)"
        @toggle-grid="gridEnabled = !gridEnabled"
      />
    </div>

    <UnitInfo
      :unit="gameState.selectedUnit"
      :current-player="gameState.currentPlayer"
      @deselect="deselectUnit"
    />

    <UnitShop
      v-if="showShop && shopSpawnPoint"
      :row="shopSpawnPoint.row"
      :col="shopSpawnPoint.col"
      :available-gold="myRole === 'player1' ? goldState.player1.gold : goldState.player2.gold"
      @close="showShop = false; shopSpawnPoint = null"
      @purchase="handlePurchase"
    />

    <CaptainPlacementIndicator
      v-if="gamePhase === 'placement' && isMyTurn"
      :player="myRole"
      @dismiss="placementDismissed = true"
    />

    <!-- Waiting for opponent overlay -->
    <div v-if="!isMyTurn && gamePhase === 'playing'" class="waiting-overlay">
      <div class="waiting-content">
        <div class="waiting-dot"></div>
        <span class="waiting-text">WAITING FOR OPPONENT</span>
      </div>
    </div>

    <!-- Waiting for opponent to join -->
    <div v-if="rawGame?.phase === 'WaitingForOpponent'" class="waiting-overlay">
      <div class="waiting-content">
        <div class="waiting-dot"></div>
        <span class="waiting-text">WAITING FOR OPPONENT TO JOIN</span>
        <button class="lobby-btn" @click="navigateTo('/online')">← Back to Lobby</button>
      </div>
    </div>

    <VictoryScreen
      v-if="gamePhase === 'victory' && winner"
      :winner="winner"
      :final-turn="gameState.turn"
      :units-remaining="victoryStats.unitsRemaining"
      :gold-collected="victoryStats.goldCollected"
      :victory-condition="victoryCondition"
      :player1-mvp="null"
      :player2-mvp="null"
      @restart="navigateTo('/online')"
    />
  </template>
</div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted, nextTick } from 'vue'
import GameHeader from '~~/components/UI/GameHeader.vue'
import UnitInfo from '~~/components/UI/UnitInfo.vue'
import GameBoard from '~~/components/Board/GameBoard.vue'
import UnitShop from '~~/components/Modals/UnitShop.vue'
import CaptainPlacementIndicator from '~~/components/Modals/CaptainPlacementIndicator.vue'
import VictoryScreen from '~~/components/Modals/VictoryScreen.vue'
import LeftSidebar from '~~/components/UI/LeftSidebar.vue'
import RightSidebar from '~~/components/UI/RightSidebar.vue'
import type { TerrainType } from '~~/components/Board/Cell.vue'
import type { Unit as UnitType, Player, CellPosition } from '~~/types/gameTypes'
import { getUnitDefinition } from '~~/data/unitDefinitions'
import { useOnlineGameAdapter } from '~~/composables/useOnlineGameAdapter'

const BOARD_SIZE = 8
const COLS_PER_ROW = 8

interface Props {
  gameId: number
}

const props = defineProps<Props>()

const { user } = useAuth()
const gameApi = useGameApi()
const { getMapJson } = useMapApi()

// Adapter: maps API DTOs → local game state shapes
const {
  gameState,
  goldState,
  flagState,
  doomsdayState,
  gamePhase,
  winner,
  victoryCondition,
  myRole,
  isMyTurn,
  rawGame,
  recentActions,
  applyGameState: applyDto,
  getFlagOwner,
  isFlagContested,
} = useOnlineGameAdapter(user.value?.id ?? '')

// UI state
const soundEnabled = ref(true)
const animationSpeed = ref(1)
const gridEnabled = ref(false)
const showShop = ref(false)
const shopSpawnPoint = ref<{ row: number; col: number } | null>(null)
const placementDismissed = ref(false)
const validMoves = ref<CellPosition[]>([])
const validAttacks = ref<CellPosition[]>([])
const errorMsg = ref('')

// Explosion tracking (for GameBoard)
interface ExplosionData { id: string; row: number; col: number }
const explosions = ref<ExplosionData[]>([])

// GameBoard ref for sounds/animations
const gameBoardRef = ref<any>(null)

// Terrain map
const terrainMap = new Map<string, TerrainType>()

let pollTimer: ReturnType<typeof setInterval> | null = null

// Placement zone
const placementZone = computed(() => {
  if (gamePhase.value !== 'placement' || !isMyTurn.value) return null
  return {
    player: myRole.value,
    cols: myRole.value === 'player1' ? [0, 1, 2] : [5, 6, 7],
  }
})

// Victory stats
const victoryStats = computed(() => {
  if (!winner.value) return { unitsRemaining: 0, goldCollected: 0 }
  const winnerGold = winner.value === 'player1' ? goldState.player1.gold : goldState.player2.gold
  const winnerUnits = gameState.units.filter(u => u.player === winner.value).length
  return { unitsRemaining: winnerUnits, goldCollected: winnerGold }
})

// ── Lifecycle ───────────────────────────────────────────────────────
onMounted(async () => {
  await loadGame()
  pollTimer = setInterval(async () => {
    if (!isMyTurn.value && gamePhase.value !== 'victory') {
      await loadGame()
    }
  }, 5000)
})

onUnmounted(() => {
  if (pollTimer) clearInterval(pollTimer)
})

// ── Load game state ─────────────────────────────────────────────────
async function loadGame() {
  try {
    const dto = await gameApi.getGame(props.gameId)
    const prevUnits = [...gameState.units]
    applyDto(dto)

    // Load terrain once
    if (terrainMap.size === 0 && dto.mapId) {
      try {
        const data = await getMapJson(dto.mapId)
        data.forEach(([key, value]: [string, string]) => {
          terrainMap.set(key, value as TerrainType)
        })
      } catch {}
    }
  } catch (e: any) {
    errorMsg.value = e?.data?.error || 'Failed to load game'
  }
}

// ── Terrain helpers ─────────────────────────────────────────────────
function getCellTerrain(row: number, col: number): TerrainType {
  return terrainMap.get(`${row}-${col}`) || 'void'
}

function getUnitAt(row: number, col: number): UnitType | undefined {
  return gameState.units.find(u => u.row === row && u.col === col)
}

// ── Cell click handler ──────────────────────────────────────────────
async function onCellClick(row: number, col: number) {
  if (!isMyTurn.value) return

  // Placement phase
  if (gamePhase.value === 'placement') {
    try {
      const result = await gameApi.placeUnit(props.gameId, 'captain', row, col)
      applyDto(result)
      // Play spawn sound for the captain
      nextTick(() => {
        const captain = gameState.units.find(u => u.unitType === 'captain' && u.player === myRole.value)
        if (captain && gameBoardRef.value) {
          gameBoardRef.value.playUnitSpawnSound(captain.id)
        }
      })
    } catch (e: any) {
      errorMsg.value = e?.data?.error || 'Cannot place here'
      setTimeout(() => (errorMsg.value = ''), 3000)
    }
    return
  }

  // Playing phase
  const clickedUnit = getUnitAt(row, col)
  const terrain = getCellTerrain(row, col)

  // Move to a valid move cell
  if (gameState.selectedUnit && validMoves.value.some(m => m.row === row && m.col === col)) {
    try {
      const result = await gameApi.moveUnit(props.gameId, gameState.selectedUnit.id, row, col)
      applyDto(result)
      deselectUnit()
    } catch (e: any) {
      errorMsg.value = e?.data?.error || 'Move failed'
      setTimeout(() => (errorMsg.value = ''), 3000)
    }
    return
  }

  // Attack a valid target
  if (
    gameState.selectedUnit &&
    clickedUnit &&
    validAttacks.value.some(a => a.row === row && a.col === col)
  ) {
    try {
      const attackerId = gameState.selectedUnit.id
      const attackerDef = getUnitDefinition(gameState.selectedUnit.unitType)
      const defenderBefore = { ...clickedUnit }

      // Trigger attack animation
      if (gameBoardRef.value) {
        gameBoardRef.value.triggerAttackAnimation(
          attackerDef.attackAnimation,
          gameState.selectedUnit.row,
          gameState.selectedUnit.col,
          clickedUnit.row,
          clickedUnit.col,
          attackerDef.attackAnimationDuration,
        )
      }

      // Play attack sound
      const soundDelay = attackerDef.attackAnimation === 'charged-blast' ? 0 : 100
      setTimeout(() => {
        if (gameBoardRef.value) gameBoardRef.value.playUnitAttackSound(attackerId)
      }, soundDelay)

      const result = await gameApi.attackUnit(props.gameId, attackerId, clickedUnit.id)

      // Detect death or hurt from response
      const targetAfter = (result.units || []).find((u: any) => u.unitId === clickedUnit.id)
      if (!targetAfter) {
        // Unit died
        setTimeout(() => {
          if (gameBoardRef.value) gameBoardRef.value.playUnitDeathSound(clickedUnit.id)
        }, attackerDef.attackAnimationDuration * 0.5)

        const defenderDef = getUnitDefinition(clickedUnit.unitType)
        if (defenderDef.explodeOnDeath) {
          setTimeout(() => {
            const eid = `explosion-${Date.now()}-${Math.random()}`
            explosions.value.push({ id: eid, row: clickedUnit.row, col: clickedUnit.col })
            setTimeout(() => {
              const idx = explosions.value.findIndex(e => e.id === eid)
              if (idx !== -1) explosions.value.splice(idx, 1)
            }, 1200)
          }, attackerDef.attackAnimationDuration)
        }

        // Delay state update so death animation plays
        setTimeout(() => {
          applyDto(result)
          deselectUnit()
        }, Math.max(attackerDef.attackAnimationDuration + 500, 1500))
      } else {
        // Unit hurt
        setTimeout(() => {
          if (gameBoardRef.value) gameBoardRef.value.playUnitHurtSound(clickedUnit.id)
        }, attackerDef.attackAnimationDuration * 0.7)

        setTimeout(() => {
          applyDto(result)
          deselectUnit()
        }, attackerDef.attackAnimationDuration + 200)
      }
    } catch (e: any) {
      errorMsg.value = e?.data?.error || 'Attack failed'
      setTimeout(() => (errorMsg.value = ''), 3000)
    }
    return
  }

  // Open shop on spawn cell
  if (!clickedUnit && terrain === 'spawn') {
    const isMySpawnSide =
      (myRole.value === 'player1' && col <= 3) || (myRole.value === 'player2' && col >= 4)
    if (isMySpawnSide) {
      shopSpawnPoint.value = { row, col }
      showShop.value = true
      return
    }
  }

  // Select own unit
  if (clickedUnit && clickedUnit.player === myRole.value && clickedUnit.actionsRemaining > 0) {
    await selectUnit(clickedUnit)
    return
  }

  // Show enemy info
  if (clickedUnit && clickedUnit.player !== myRole.value) {
    gameState.selectedUnit = clickedUnit
    validMoves.value = []
    validAttacks.value = []
    return
  }

  // Deselect
  deselectUnit()
}

// ── Select a unit & fetch valid moves/attacks ───────────────────────
async function selectUnit(unit: UnitType) {
  gameState.selectedUnit = unit
  validMoves.value = []
  validAttacks.value = []

  try {
    const [moves, attacks] = await Promise.all([
      gameApi.getValidMoves(props.gameId, unit.id),
      gameApi.getValidAttacks(props.gameId, unit.id),
    ])
    validMoves.value = moves || []
    validAttacks.value = attacks || []
  } catch {}
}

function deselectUnit() {
  gameState.selectedUnit = null
  validMoves.value = []
  validAttacks.value = []
}

// ── End turn ────────────────────────────────────────────────────────
async function handleEndTurn() {
  if (!isMyTurn.value) return
  try {
    const result = await gameApi.endTurn(props.gameId)
    applyDto(result)
    deselectUnit()
  } catch (e: any) {
    errorMsg.value = e?.data?.error || 'Failed to end turn'
    setTimeout(() => (errorMsg.value = ''), 3000)
  }
}

// ── Purchase ────────────────────────────────────────────────────────
async function handlePurchase(unitType: any, cost: number) {
  if (!shopSpawnPoint.value) return
  try {
    const result = await gameApi.purchaseUnit(
      props.gameId,
      unitType,
      shopSpawnPoint.value.row,
      shopSpawnPoint.value.col,
    )
    applyDto(result)
    showShop.value = false
    shopSpawnPoint.value = null

    // Play spawn sound for the new unit
    nextTick(() => {
      const newUnit = gameState.units.find(
        u => u.row === result.units?.slice(-1)?.[0]?.row && u.col === result.units?.slice(-1)?.[0]?.col,
      )
      if (newUnit && gameBoardRef.value) {
        gameBoardRef.value.playUnitSpawnSound(newUnit.id)
      }
    })
  } catch (e: any) {
    errorMsg.value = e?.data?.error || 'Purchase failed'
    setTimeout(() => (errorMsg.value = ''), 3000)
  }
}

// ── Forfeit ─────────────────────────────────────────────────────────
async function handleForfeit() {
  if (!confirm('Are you sure you want to forfeit the match?')) return
  try {
    const result = await gameApi.forfeitGame(props.gameId)
    applyDto(result)
  } catch (e: any) {
    errorMsg.value = e?.data?.error || 'Failed to forfeit'
  }
}

function handleReturnToLobby() {
  if (gamePhase.value === 'victory' || confirm('Return to lobby? You can resume this game later.')) {
    navigateTo('/online')
  }
}
</script>

<style scoped>
.game-container {
  width: 100vw;
  height: 100vh;
  background: #0a0a0a;
  display: flex;
  flex-direction: column;
  overflow: hidden;
  position: relative;
}

.game-content {
  display: flex;
  flex: 1;
  overflow: hidden;
}

.loading-screen {
  display: flex;
  align-items: center;
  justify-content: center;
  min-height: 100vh;
  color: #93c5fd;
}

.loading-content {
  text-align: center;
}

.loading-title {
  font-family: 'Orbitron', sans-serif;
  font-size: 1.5rem;
  letter-spacing: 0.2rem;
  margin: 1rem 0 0.5rem;
}

.loading-text {
  color: rgba(147, 197, 253, 0.5);
}

.spinner {
  width: 40px;
  height: 40px;
  border: 3px solid rgba(96, 165, 250, 0.2);
  border-top-color: #60a5fa;
  border-radius: 50%;
  margin: 0 auto;
  animation: spin 1s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

.waiting-overlay {
  position: fixed;
  top: 0;
  right: 0;
  z-index: 50;
  padding: 1rem;
  pointer-events: none;
}

.waiting-content {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  background: rgba(10, 10, 28, 0.85);
  border: 1px solid rgba(96, 165, 250, 0.3);
  padding: 0.75rem 1.25rem;
  backdrop-filter: blur(10px);
  pointer-events: auto;
}

.waiting-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #f59e0b;
  box-shadow: 0 0 8px #f59e0b;
  animation: pulse-dot 1.5s ease-in-out infinite;
}

@keyframes pulse-dot {
  0%, 100% { opacity: 1; }
  50% { opacity: 0.3; }
}

.waiting-text {
  font-family: 'Orbitron', sans-serif;
  font-size: 0.65rem;
  letter-spacing: 0.15rem;
  color: #f59e0b;
}

.lobby-btn {
  background: transparent;
  border: 1px solid rgba(96, 165, 250, 0.3);
  color: #93c5fd;
  font-family: 'Orbitron', sans-serif;
  font-size: 0.6rem;
  letter-spacing: 0.1rem;
  padding: 4px 10px;
  cursor: pointer;
  margin-left: 0.5rem;
}

.lobby-btn:hover {
  border-color: rgba(96, 165, 250, 0.7);
  color: #fff;
}
</style>
