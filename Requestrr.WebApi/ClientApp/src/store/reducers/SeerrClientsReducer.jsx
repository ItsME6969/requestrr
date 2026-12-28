import { SEERR_SET_CLIENT } from "../actions/SeerrClientActions"
import { SEERR_SET_RADARR_SERVICE_SETTINGS } from "../actions/SeerrClientRadarrActions"
import { SEERR_LOAD_RADARR_SERVICE_SETTINGS } from "../actions/SeerrClientRadarrActions"
import { SEERR_SET_SONARR_SERVICE_SETTINGS } from "../actions/SeerrClientSonarrActions"
import { SEERR_LOAD_SONARR_SERVICE_SETTINGS } from "../actions/SeerrClientSonarrActions"

export default function SeerrClientsReducer(state = {}, action) {
  var newState;
  var newSeerr

  if (action.type === SEERR_SET_CLIENT) {
    return {
      ...state,
      seerr: action.payload.seerr,
      client: "Seerr"
    };
  } else if (action.type === SEERR_LOAD_RADARR_SERVICE_SETTINGS) {
    newState = { ...state };
    newSeerr = { ...newState.seerr };

    newSeerr.isLoadinRadarrServiceSettings = action.payload;

    newState.seerr = newSeerr;

    return newState;
  } else if (action.type === SEERR_SET_RADARR_SERVICE_SETTINGS) {
    newState = { ...state };
    newSeerr = { ...newState.seerr };

    newSeerr.isLoadinRadarrServiceSettings = false;
    newSeerr.hasLoadedRadarrServiceSettings = true;
    newSeerr.isRadarrServiceSettingsValid = action.payload.ok;
    newSeerr.radarrServiceSettings = action.payload.data;

    newState.seerr = newSeerr;

    return newState;
  } else if (action.type === SEERR_LOAD_SONARR_SERVICE_SETTINGS) {
    newState = { ...state };
    newSeerr = { ...newState.seerr };

    newSeerr.isLoadinSonarrServiceSettings = action.payload;

    newState.seerr = newSeerr;

    return newState;
  } else if (action.type === SEERR_SET_SONARR_SERVICE_SETTINGS) {
    newState = { ...state };
    newSeerr = { ...newState.seerr };

    newSeerr.isLoadinSonarrServiceSettings = false;
    newSeerr.hasLoadedSonarrServiceSettings = true;
    newSeerr.isSonarrServiceSettingsValid = action.payload.ok;
    newSeerr.sonarrServiceSettings = action.payload.data;

    newState.seerr = newSeerr;

    return newState;
  }

  return { ...state };
}