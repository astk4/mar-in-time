import { Component, ElementRef, ViewChild } from '@angular/core';
import { initMainMap, addMarkers, registerOnMapClickCallback, setOsConfigData, invalidateMapSize } 
  from './leaflet-logic/main_map.js';
import { initSignalR } from './signalr-connection.js'
import { MapToUiService } from '../map-to-ui-service.js';
import { ConfigDataService } from '../config-service.js';

@Component({
  selector: 'main-map',
  imports: [],
  templateUrl: './main-map.html',
  styleUrl: './main-map.css',
})
export class MainMap {

  mapDiv: ElementRef<HTMLElement>;
  
  constructor(private mapToUiService: MapToUiService, 
              private configService: ConfigDataService,
              element: ElementRef<HTMLElement>)
  {
    this.mapDiv = element;
    setOsConfigData(this.configService.configData);
  }

  ngAfterViewInit() {
    initSignalR();
    initMainMap();
    addMarkers();
    registerOnMapClickCallback(this.onMapClick.bind(this));
    
    const observer = new ResizeObserver(() => {
      console.log("map resized!");
      invalidateMapSize();
    });
    observer.observe(this.mapDiv.nativeElement);
  }

  onMapClick(lat: number, lng: number) {
    this.mapToUiService.send({ lat, lng });
  }
}
