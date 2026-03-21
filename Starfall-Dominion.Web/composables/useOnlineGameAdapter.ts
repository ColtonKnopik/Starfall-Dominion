import { reactive, ref, computed } from 'vue'
import type { Unit, Player, CellPosition } from '~~/types/gameTypes'
import type { TerrainType } from '~~/components/Board/Cell.vue'

/**
 * Maps a GameDetailResponseDto from the backend API to the exact reactive
 * shapes that Game.vue's shared child components (GameBoard, GameHeader, etc.) consume.
 */
export const useOnlineGameAdapter = (myUserId: string) => {
  // ── Reactive state (same shapes as Game.vue) ──────────────────────
  const gameState = reactive<{
    units: Unit[]
    selectedUnit: Unit | null
    currentPlayer: Player
    turn: number
  }>({
    units: [],
    selectedUnit: null,
    currentPlayer: 'player1',
    turn: 1,
  })

  const goldState = reactive({
    player1: { gold: 100, income: 10 },
    player2: { gold: 100, income: 10 },
  })

  const flagState = reactive<Map<string, { owner: Player | null; contestedBy: Player | null }>>(new Map())

  const doomsdayState = reactive({
    controllingPlayer: null as Player | null,
    turnsHeld: 0,
    threshold: 4,
  })

  type GamePhase = 'loading' | 'placement' | 'playing' | 'victory'
  const gamePhase = ref<GamePhase>('loading')
  const winner = ref<Player | null>(null)
  type VictoryCondition = 'captain-eliminated' | 'doomsday' | 'forfeit' | 'timeout'
  const victoryCondition = ref<VictoryCondition>('captain-eliminated')

  // Which seat the local user occupies
  const myRole = ref<Player>('player1')
  const isMyTurn = computed(() => gameState.currentPlayer === myRole.value)

  // Track IDs for mapping
  let player1Id = ''
  let player2Id = ''

  // Raw DTO for metadata (mapId, names, etc.)
  const rawGame = ref<any>(null)

  const recentActions = ref<Array<{ turn: number; text: string }>>([])

  // ── Apply a GameDetailResponseDto ─────────────────────────────────
  function applyGameState(dto: any) {
    rawGame.value = dto
    player1Id = dto.player1Id
    player2Id = dto.player2Id ?? ''

    // Determine which seat the local user occupies
    myRole.value = dto.player1Id === myUserId ? 'player1' : 'player2'

    // Map current player
    gameState.currentPlayer = dto.currentPlayerId === dto.player1Id ? 'player1' : 'player2'
    gameState.turn = dto.turn

    // Map units
    gameState.units = (dto.units || []).map((u: any) => mapUnit(u))

    // Preserve selection if the unit still exists and still has actions
    if (gameState.selectedUnit) {
      const still = gameState.units.find(u => u.id === gameState.selectedUnit!.id)
      gameState.selectedUnit = still && still.actionsRemaining > 0 ? still : null
    }

    // Gold
    goldState.player1.gold = dto.player1Gold
    goldState.player1.income = dto.player1Income
    goldState.player2.gold = dto.player2Gold
    goldState.player2.income = dto.player2Income

    // Flags
    flagState.clear()
    for (const f of dto.flags || []) {
      const key = `${f.row}-${f.col}`
      flagState.set(key, {
        owner: ownerIdToPlayer(f.ownerId),
        contestedBy: ownerIdToPlayer(f.contestedById),
      })
    }

    // Doomsday
    doomsdayState.controllingPlayer = ownerIdToPlayer(dto.doomsdayControllingPlayerId)
    doomsdayState.turnsHeld = dto.doomsdayTurnsHeld ?? 0
    doomsdayState.threshold = dto.doomsdayThreshold ?? 4

    // Phase
    const phaseStr: string = dto.phase
    if (phaseStr === 'Placement') gamePhase.value = 'placement'
    else if (phaseStr === 'Playing') gamePhase.value = 'playing'
    else if (phaseStr === 'Victory') gamePhase.value = 'victory'
    else if (phaseStr === 'WaitingForOpponent') gamePhase.value = 'loading'
    else gamePhase.value = 'loading'

    // Winner
    if (dto.winnerId) {
      winner.value = dto.winnerId === dto.player1Id ? 'player1' : 'player2'
    } else {
      winner.value = null
    }

    // Victory condition
    if (dto.victoryCondition) {
      const vc = dto.victoryCondition.toLowerCase()
      if (vc === 'captaineliminated') victoryCondition.value = 'captain-eliminated'
      else if (vc === 'doomsday') victoryCondition.value = 'doomsday'
      else if (vc === 'forfeit') victoryCondition.value = 'forfeit'
      else if (vc === 'timeout') victoryCondition.value = 'timeout'
    }

    // Recent actions
    recentActions.value = (dto.recentActions || [])
      .slice()
      .reverse()
      .map((a: any) => ({ turn: a.turn, text: a.details || a.actionType }))
  }

  // ── Helpers ───────────────────────────────────────────────────────
  function ownerIdToPlayer(ownerId: string | null | undefined): Player | null {
    if (!ownerId) return null
    return ownerId === player1Id ? 'player1' : 'player2'
  }

  function mapUnit(u: any): Unit {
    return {
      id: u.unitId,
      name: u.unitType.charAt(0).toUpperCase() + u.unitType.slice(1),
      unitType: u.unitType,
      player: u.ownerId === player1Id ? 'player1' : 'player2',
      row: u.row,
      col: u.col,
      health: u.health,
      maxHealth: u.maxHealth,
      attackPower: u.attackPower,
      moveRange: u.moveRange,
      attackRange: u.attackRange,
      actionsRemaining: u.actionsRemaining,
      maxActions: u.maxActions,
    }
  }

  function getFlagOwner(row: number, col: number): Player | null {
    return flagState.get(`${row}-${col}`)?.owner ?? null
  }

  function isFlagContested(row: number, col: number): boolean {
    return (flagState.get(`${row}-${col}`)?.contestedBy ?? null) !== null
  }

  return {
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
    applyGameState,
    getFlagOwner,
    isFlagContested,
  }
}
