-- Contraejemplo: memoria de 16x8 con lectura SINCRONA (q se registra en el flanco); no es lectura asincrona, asi que la regla de memoria asincrona no debe aplicar (yosys puede mapearla a RAM de bloque).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity arm_sync_read16x8 is
  port (
    clk  : in  std_logic;
    we   : in  std_logic;
    addr : in  unsigned(3 downto 0);
    din  : in  std_logic_vector(7 downto 0);
    q    : out std_logic_vector(7 downto 0)
  );
end entity arm_sync_read16x8;

architecture rtl of arm_sync_read16x8 is
  type mem_t is array (0 to 15) of std_logic_vector(7 downto 0);
  signal mem : mem_t := (others => (others => '0'));
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' then
        mem(to_integer(addr)) <= din;
      end if;
      q <= mem(to_integer(addr));
    end if;
  end process;
end architecture rtl;
