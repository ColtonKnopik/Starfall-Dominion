export const useGameApi = () => {
  const config = useRuntimeConfig()
  const baseUrl = config.public.apiBase
  const { authFetch } = useAuth()

  // Game Management
  const createGame = async (mapId: number) => {
    return await authFetch<any>(`${baseUrl}/games`, {
      method: 'POST',
      body: { mapId }
    })
  }

  const getGame = async (gameId: number) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}`)
  }

  const getGames = async (filter?: string) => {
    const query = filter ? `?filter=${filter}` : ''
    return await authFetch<any>(`${baseUrl}/games${query}`)
  }

  const getOpenGames = async () => {
    return await authFetch<any>(`${baseUrl}/games/open`)
  }

  const joinGame = async (gameId: number) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}/join`, {
      method: 'POST'
    })
  }

  // Unit Placement
  const placeUnit = async (gameId: number, unitType: string, row: number, col: number) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}/place`, {
      method: 'POST',
      body: { unitType, row, col }
    })
  }

  // Movement
  const moveUnit = async (gameId: number, unitId: string, toRow: number, toCol: number) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}/move`, {
      method: 'POST',
      body: { unitId, toRow, toCol }
    })
  }

  // Attack
  const attackUnit = async (gameId: number, attackerUnitId: string, targetUnitId: string) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}/attack`, {
      method: 'POST',
      body: { attackerUnitId, targetUnitId }
    })
  }

  // Purchase
  const purchaseUnit = async (gameId: number, unitType: string, row: number, col: number) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}/purchase`, {
      method: 'POST',
      body: { unitType, row, col }
    })
  }

  // Turn Management
  const endTurn = async (gameId: number) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}/end-turn`, {
      method: 'POST'
    })
  }

  // Forfeit
  const forfeitGame = async (gameId: number) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}/forfeit`, {
      method: 'POST'
    })
  }

  // Valid Moves/Attacks
  const getValidMoves = async (gameId: number, unitId: string) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}/valid-moves/${unitId}`)
  }

  const getValidAttacks = async (gameId: number, unitId: string) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}/valid-attacks/${unitId}`)
  }

  // Delete completed game
  const deleteGame = async (gameId: number) => {
    return await authFetch<any>(`${baseUrl}/games/${gameId}`, {
      method: 'DELETE'
    })
  }

  return {
    createGame,
    getGame,
    getGames,
    getOpenGames,
    joinGame,
    placeUnit,
    moveUnit,
    attackUnit,
    purchaseUnit,
    endTurn,
    forfeitGame,
    getValidMoves,
    getValidAttacks,
    deleteGame
  }
}
